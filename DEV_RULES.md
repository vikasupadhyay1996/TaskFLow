# TaskFlow: Engineering & Development Rules (Dev Rules)
**Standard:** Senior Software Engineering & Architecture Guidelines  
**Target:** .NET 10 • C# 13 • SQL Server • EF Core 10 • RabbitMQ • React + TypeScript

---

## 1. Architectural Principles & Module Boundaries

### 1.1. Modular Monolith Architecture
- **Single Deployable Unit:** All modules run within a single web process for simplicity and low operational overhead, but retain strict logical boundaries.
- **Identified Modules:**
  1. `Identity`: User accounts, credentials, claims, role management.
  2. `Projects`: Project metadata, lifecycle, memberships.
  3. `Tasks`: Task items, subtasks, assignments, status transitions, comments, activity log.
  4. `Files`: File attachment storage abstraction, uploads, metadata, downloads.
  5. `Notifications`: Outbox events, RabbitMQ producer/consumer, email delivery.
- **Cross-Module Boundaries:**
  - **No Direct Table Joins:** A module must **NEVER** join or directly query another module's database tables or internal `DbContext`.
  - **Interaction Mechanisms:** Communication between modules must occur solely via:
    1. Public Application Interfaces (contracts).
    2. Asynchronous Integration Events (via Outbox / RabbitMQ).

### 1.2. Strict N-Layer Dependency Direction
The solution strictly follows Dependency Inversion:
```
[ API / Presentation Layer ]
           │
           ▼
[ Application Layer ]  ──► defines abstractions (interfaces)
     │            ▲
     ▼            │
[ Domain Layer ]  │
     ▲            │
     │            │
[ Infrastructure Layer ] ──► implements application abstractions & EF Core
```
- **Domain Layer:** Pure C# POCOs. **Zero** references to EF Core, ASP.NET Core, RabbitMQ, or third-party libraries.
- **Application Layer:** Use cases, commands, queries, DTOs, domain event handlers, interface definitions. Independent of HTTP and persistence mechanisms.
- **Infrastructure Layer:** EF Core `DbContext`, SQL Server configurations, external services (RabbitMQ, File Storage, SMTP). Implements Application interfaces.
- **API / Presentation Layer:** HTTP controllers/endpoints, middleware, OpenAPI, dependency injection wiring.

---

## 2. Coding & C# 13 / .NET 10 Standards

### 2.1. Language & Typing
- **Nullable Reference Types:** Enabled project-wide (`<Nullable>enable</Nullable>`). Zero unhandled null warnings tolerated.
- **Explicit vs. Var:**
  - Use `var` only when the type is obvious from the right-hand side (e.g., `var project = new Project();`, `var list = new List<string>();`).
  - Use explicit types when the type is not immediately evident (e.g., `TaskResponse response = await service.GetAsync(id);`).
- **Immutability:**
  - Use `record` or `record struct` for DTOs, integration events, and value objects.
  - Make DTO properties `init`-only (`public string Title { get; init; }`).
- **Date & Time Standards:**
  - **All** timestamps stored and transmitted must be in **UTC** (`DateTimeOffset` or `DateTime` with `DateTimeKind.Utc`).
  - Never call `DateTime.Now`; always use `TimeProvider.System.GetUtcNow()` or `DateTime.UtcNow`.
  - Timezone conversion to local time is exclusively the responsibility of the client application.

### 2.2. Domain Modeling & Invariants
- **Avoid Anemic Domain Models:** Encapsulate business logic and state transitions inside Domain Entities or Domain Services, rather than writing procedural code in controllers.
- **Entity State Protection:**
  - Entity property setters should be `private` or `protected` where business invariants exist.
  - Expose expressive domain methods (e.g., `task.AssignTo(memberId, currentActor)`, `task.TransitionStatus(newStatus)`).
- **Validation Separation:**
  - **Format / Input Validation:** Handled in Application layer via FluentValidation (e.g., non-empty strings, email format, string lengths).
  - **Domain Invariants:** Enforced inside Domain entities (e.g., cannot mark task `Done` if checklist items incomplete, cannot assign a task to a non-project member).

---

## 3. Data Access & EF Core 10 Guidelines

### 3.1. Entity Framework Core Best Practices
- **No Generic Repositories by Default:** Use EF Core `DbContext` directly in Application/Infrastructure query handlers. EF Core is already an implementation of the Unit of Work and Repository patterns.
- **Explicit Configurations:**
  - Never use Data Annotations (`[Required]`, `[MaxLength]`) on domain entities.
  - Configure all entity relationships, keys, table names, and column types using Fluent API via `IEntityTypeConfiguration<T>` in Infrastructure.
- **Read-Only Query Performance:**
  - Use `.AsNoTracking()` for all queries that do not modify state.
  - Project directly to DTOs via `.Select()` to avoid loading full entity graphs into memory (prevents N+1 queries and over-fetching).
- **Concurrency Protection:**
  - Add a concurrency token (`RowVersion` / `byte[]`) to entities subject to concurrent updates (specifically `TaskItem`).
  - Handle `DbUpdateConcurrencyException` explicitly by returning HTTP `409 Conflict`.

### 3.2. Deletion & Audit Integrity
- **Soft Delete Policy:** Projects and Tasks must support soft deletion (`IsDeleted`, `DeletedAtUtc`, `DeletedByUserId`) to preserve historical and audit integrity.
- **Explicit Foreign Key Deletes:**
  - Set `OnDelete(DeleteBehavior.Restrict)` on parent-child tasks and critical foreign keys.
  - Avoid `Cascade` deletes that silently obliterate audit logs, comments, or subtasks.
- **Migrations Discipline:**
  - Never execute `Database.EnsureCreated()` in production code.
  - Generate and review SQL scripts generated by `dotnet ef migrations add` before applying to shared environments.

---

## 4. API & HTTP Conventions

### 4.1. Routing & REST Semantics
- **URI Structure:** `/api/v1/{module-or-resource}` (kebab-case for endpoints: `/api/v1/projects/{projectId}/tasks`).
- **HTTP Status Codes:**
  - `200 OK`: Successful read or update returning a payload.
  - `201 Created`: Successful creation; must include `Location` header pointing to new resource URI.
  - `204 No Content`: Successful operation returning no body.
  - `400 Bad Request`: Input validation failures or malformed payload.
  - `401 Unauthorized`: Unauthenticated caller (token missing, invalid, or expired).
  - `403 Forbidden`: Authenticated, but caller lacks necessary role or resource-level permission.
  - `404 Not Found`: Resource does not exist or caller is unauthorized to know of its existence.
  - `409 Conflict`: State violation (e.g. invalid state machine jump, concurrency version clash, duplicate key).

### 4.2. Error Responses (RFC 7807 ProblemDetails)
- All error responses must adhere strictly to the RFC 7807 `ProblemDetails` schema.
- Every error response must include:
  - `type`: URI identifier for the error type.
  - `title`: Short human-readable summary.
  - `status`: Matching HTTP status code.
  - `detail`: Specific error message.
  - `instance`: Request path.
  - `traceId`: Distributed correlation identifier.
- **No Stack Traces in Production:** Detailed stack traces and internal exceptions must be stripped in non-Development environments.

### 4.3. List Endpoints: Pagination & Sorting
- **Bounded Pagination:** All list endpoints must require `page` and `pageSize`. Enforce `pageSize <= 50`. Unbounded queries (`SELECT * FROM Tasks`) are strictly prohibited.
- **Sort Allowlists:** Never pass user-supplied sort strings directly into SQL or dynamic LINQ. Compare against an approved enum/allowlist of sortable columns.

---

## 5. Security & Authorization Rules

### 5.1. Authentication & Secrets
- **Password Security:** Use ASP.NET Core Identity with PBKDF2/Argon2 password hashing. Never store, transmit, or log raw passwords.
- **JWT Handling:**
  - Validate Issuer, Audience, Lifetime, and Signing Key.
  - Store tokens securely on the client; avoid storing sensitive long-lived tokens in unencrypted `localStorage`.
- **Zero Secrets in Code:**
  - **NEVER** commit connection strings, JWT signing keys, or credentials to Git.
  - Use `dotnet user-secrets` in development and Environment Variables / Key Vault in production.

### 5.2. Granular Resource-Based Authorization
- **Role Checks Are Not Enough:** Checking `[Authorize(Roles = "Employee")]` or `[Authorize(Roles = "ProjectManager")]` is strictly insufficient.
- **Mandatory Resource Validation:**
  - Project Managers can only create tasks, assign members, or edit projects they are assigned to.
  - Employees can only update task status for tasks assigned directly to them.
  - Enforce these checks via custom `IAuthorizationRequirement` / `AuthorizationHandler` or Application use-case guards.

### 5.3. File Attachment Security
- **File Storage Abstraction:** Abstract physical storage behind an `IFileStorageService` interface.
- **Storage Keys:** Never use user-supplied file names on disk. Store files under cryptographically random GUID keys (`{guid}.dat`).
- **Validation:** Enforce strict file extension allowlists (`.pdf`, `.png`, `.jpg`, `.docx`), verify MIME types, and enforce maximum file size limits (e.g., 10MB).
- **Authorized Downloads:** Serve files exclusively through authenticated API streaming endpoints that verify the user's project/task permissions.

---

## 6. Messaging, Outbox & Resiliency Rules

### 6.1. Transactional Outbox Pattern
- **No Dual Writes:** Never publish an event directly to RabbitMQ in the same method without an Outbox. If RabbitMQ is unavailable, or if the database rollback occurs, data will become inconsistent.
- **Outbox Invariant:**
  - Business state change + Outbox record creation **MUST** happen within the **same** database transaction:
    ```csharp
    using var transaction = await dbContext.Database.BeginTransactionAsync();
    // 1. Update Task
    // 2. Insert into NotificationOutbox
    await dbContext.SaveChangesAsync();
    await transaction.CommitAsync();
    ```
- A dedicated background worker polls unprocessed outbox records, publishes to RabbitMQ, and marks them processed.

### 6.2. RabbitMQ & Idempotent Consumers
- **Durable Infrastructure:** Declare durable exchanges (`topic` or `direct`) and durable queues with persistent message delivery (`delivery_mode = 2`).
- **At-Least-Once Delivery & Idempotency:**
  - RabbitMQ guarantees at-least-once delivery, not exactly-once.
  - All message consumers must be idempotent. Keep a `ProcessedMessages` table storing `(MessageId, ProcessedAtUtc)` to detect and safely ignore duplicate messages.
- **Dead-Letter Handling:**
  - Route messages that exceed maximum retries (e.g., 3 attempts) to a Dead-Letter Queue (`DLQ`) for inspection without blocking queue processing.

---

## 7. Logging & Observability

### 7.1. Structured Logging (Serilog)
- **Structured Data:** Use message templates with named parameters (`_logger.LogInformation("Task {TaskId} transitioned to {Status} by {UserId}", taskId, status, userId)`). Never use string interpolation (`$"..."`) in log calls.
- **Correlation ID:**
  - Accept `X-Correlation-Id` header on incoming requests; generate a new GUID if absent.
  - Push `CorrelationId` to Serilog `LogContext` so every log entry across the API and async workers shares the same correlation identifier.
- **Data Redaction:** Never log sensitive payloads: passwords, JWT tokens, credit card numbers, or raw file byte contents.

### 7.2. Health Checks
- Provide `/health/live` (basic liveness probe).
- Provide `/health/ready` (readiness probe verifying database connectivity and message broker reachability).

---

## 8. Testing Standards & Quality Gates

### 8.1. Test Strategy & Structure
- **Unit Tests (`TaskFlow.UnitTests`):**
  - Target: Pure domain logic, state machine transitions, entity invariants, FluentValidation rules.
  - Requirement: Fast execution (milliseconds), zero database or network dependencies.
- **Integration Tests (`TaskFlow.IntegrationTests`):**
  - Target: Real API pipeline using `WebApplicationFactory<Program>`, authenticating requests, testing database queries against a real SQL Server test container/database.
  - Focus on negative cases: Concurrency conflicts (`409`), unauthorized access (`403`), non-existent entities (`404`).

### 8.2. Test Naming Convention
- Every test method must follow:
  ```
  UnitOfWork_StateUnderTest_ExpectedBehavior
  ```
  *Examples:*
  - `TransitionStatus_WhenTaskIsBlocked_ShouldAllowReturnToActiveState`
  - `AssignTask_WhenUserIsNotProjectMember_ShouldThrowValidationException`
  - `UpdateTask_WhenRowVersionMismatch_ShouldReturn409Conflict`

---

## 9. Git, Commit Discipline & Definition of Done

### 9.1. Branching & Commit Conventions
- Work in short-lived feature branches: `feature/day-06-project-creation`.
- Follow Conventional Commits syntax:
  - `feat(projects): implement create project endpoint with validation`
  - `test(tasks): add status transition unit tests for employee role`
  - `fix(auth): handle expired jwt token gracefully`
  - `docs: update decision log regarding outbox pattern`

### 9.2. Definition of Done (DoD) for Every Step
A micro-step or day's task is considered **DONE** only when:
1. Solution builds with **zero** errors and zero warnings.
2. Unit tests and relevant integration tests are implemented and passing.
3. Proper HTTP status code and RFC 7807 ProblemDetails are returned.
4. Business invariants are enforced on the server (never relying solely on UI).
5. No passwords, secrets, or raw exception traces are exposed in logs or responses.
6. Database changes are tracked through an EF Core migration.
7. Architecture review question for that step is answered and recorded in the decision log.
