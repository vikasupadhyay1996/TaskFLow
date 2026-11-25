# TaskFlow: 30-Day Micro-Level Implementation & Learning Plan
**Stack:** ASP.NET Core 10 • SQL Server (EF Core 10) • Modular Monolith • React + TypeScript • RabbitMQ  
**Methodology:** Incremental vertical slices, Test-Driven Verification, Senior Decision Logging.

---

## 📌 Implementation Philosophy & Execution Rules
1. **Micro-Pacing:** Spend ~20–30 min understanding/designing, 75–100 min implementing, and 20–30 min verifying/documenting daily.
2. **Never Jump Ahead:** Do not start Day `N+1` until Day `N` passes its automated tests, manual verification, and Definition of Done.
3. **Understand the "Why":** For every component, understand the trade-offs and failure modes (concurrency, data loss, network partition).
4. **No Premature Complexity:** Begin with a clean modular structure within a single solution; avoid distributed microservices or premature caching.

---

## 📅 Phase 1: Product Understanding & Domain Design (Days 1–3)

### Day 1: Requirement Breakdown, Boundaries & User Journeys
- **Micro-Objective:** Formalize domain boundaries, role matrices, and user journeys into explicit functional requirements.
- **Micro-Tasks:**
  1. *Task 1.1 (Role Matrix):* Document exact capabilities and hard boundaries for `Admin`, `ProjectManager`, and `Employee`.
  2. *Task 1.2 (Journey Mapping):* Map out the end-to-end operational lifecycle: User Creation → Project Setup → Membership → Parent Task → Subtasks → Assignment → Status Changes → Comments/Files → Outbox Event → Notification.
  3. *Task 1.3 (Edge Cases & Invariants):* Define policies for orphaned tasks, circular subtask hierarchies, multi-tenancy boundaries, and employee reassignment.
  4. *Task 1.4 (Acceptance Criteria):* Write Gherkin-style (`Given-When-Then`) criteria for at least 5 critical paths.
- **Verification & Testing:**
  - Walk through role matrix with a peer or self-review: Can an employee view another employee's unassigned project task? (Must be: NO).
  - Verify every edge case has a defined failure behavior.
- **Key Understanding Question:** *Can you clearly explain what each role is authorized to perform without referencing technical concepts like controllers or tables?*
- **Deliverable:** `docs/requirements.md` and `docs/business-rules.md`.

---

### Day 2: Domain Model, State Machine & Relationships
- **Micro-Objective:** Design the relational and domain entity model, parent-child hierarchy rules, and task state machine.
- **Micro-Tasks:**
  1. *Task 2.1 (Domain Sketch):* Define entities: `User`, `Role`, `Project`, `ProjectMember`, `TaskItem`, `TaskComment`, `TaskAttachment`, `TaskActivity`, `NotificationOutbox`.
  2. *Task 2.2 (Hierarchy Rules):* Define parent-child invariants: Parent and child must share the same `ProjectId`; cyclic ancestry is forbidden (`A -> B -> A`).
  3. *Task 2.3 (State Machine):* Formalize task states: `ToDo` → `InProgress` → `InReview` → `Done`, plus `Blocked`. Define permitted transitions per role.
  4. *Task 2.4 (Audit & Soft-Delete):* Specify UTC timestamp handling and soft-delete criteria for projects and tasks.
- **Verification & Testing:**
  - Create a State Transition Table matrix checking all invalid jumps (e.g., `ToDo` directly to `Done` by an Employee without review, if prohibited).
  - Trace subtask cycle detection algorithm (DFS / hierarchy path check).
- **Key Understanding Question:** *Why is `TaskItem` a rich business aggregate rather than just a dumb row with a status string and an assignee ID?*
- **Deliverable:** `docs/domain-model.md` (Mermaid ERD) and `docs/task-state-machine.md`.

---

### Day 3: Architecture Definition & API Contract Draft
- **Micro-Objective:** Establish the Modular Monolith boundaries, N-layer dependency direction, and initial REST contract.
- **Micro-Tasks:**
  1. *Task 3.1 (Solution Layout):* Define module boundaries: `Identity`, `Projects`, `Tasks`, `Files`, `Notifications`, and `BuildingBlocks` (`SharedKernel`, `Observability`, `Messaging`).
  2. *Task 3.2 (Dependency Inversion Rules):* Formulate strict dependency rules: `API -> Application -> Domain <- Infrastructure`.
  3. *Task 3.3 (API Contract Draft):* Draft OpenAPI/Swagger specifications for Project & Task endpoints with request/response DTO schemas and HTTP error conventions.
  4. *Task 3.4 (Decision Log Init):* Initialize `docs/decision-log.md` detailing why Modular Monolith was selected over Microservices.
- **Verification & Testing:**
  - Review layer dependency diagram: Confirm Domain has zero references to ASP.NET Core, EF Core, or external libraries.
- **Key Understanding Question:** *What architectural problems arise if a Controller injects `DbContext` directly to run LINQ queries?*
- **Deliverable:** `docs/architecture.md`, `docs/decision-log.md`, and initial OpenAPI draft.

---

## 📅 Phase 2: Foundation & Project Management Module (Days 4–8)

### Day 4: Solution Scaffold & API Foundation
- **Micro-Objective:** Bootstrap the .NET 10 Web API solution with health endpoints and standardized ProblemDetails.
- **Micro-Tasks:**
  1. *Task 4.1 (Scaffold):* Create `TaskFlow.sln`, `src/TaskFlow.Api`, and core module folders (`Projects`, `BuildingBlocks/SharedKernel`).
  2. *Task 4.2 (Config Setup):* Configure `appsettings.json`, `appsettings.Development.json`, and enable `user-secrets`.
  3. *Task 4.3 (OpenAPI & Health):* Configure OpenAPI (Scalar or Swagger) and register `/health` endpoint.
  4. *Task 4.4 (ProblemDetails):* Register standard RFC 7807 ProblemDetails middleware for consistent error handling.
- **Verification & Testing:**
  - Run `dotnet build` without warnings.
  - Execute `curl http://localhost:<port>/health` -> Expect `200 OK` `{ "status": "Healthy" }`.
  - Access Swagger UI in browser.
- **Key Understanding Question:** *Which configuration values belong in `appsettings.json` versus User Secrets or Environment Variables?*
- **Deliverable:** Buildable solution scaffold with Swagger and healthy test probe.

---

### Day 5: SQL Server Connection & EF Core Infrastructure
- **Micro-Objective:** Configure EF Core 10, SQL Server container, and establish migrations for the `Projects` module.
- **Micro-Tasks:**
  1. *Task 5.1 (Docker Compose):* Create `docker-compose.yml` for SQL Server 2022 local instance.
  2. *Task 5.2 (DbContext Configuration):* Implement `ProjectsDbContext` in `Projects.Infrastructure`.
  3. *Task 5.3 (Entity Mappings):* Define Fluent API configurations (`ProjectConfiguration`, `ProjectMemberConfiguration`) with composite unique index `(ProjectId, UserId)`.
  4. *Task 5.4 (First Migration):* Generate migration `Initial_Projects_Schema` and review raw SQL output.
  5. *Task 5.5 (Dev Seeder):* Implement idempotent development database seed for test projects.
- **Verification & Testing:**
  - Run `docker compose up -d sqlserver`.
  - Execute `dotnet ef database update`.
  - Verify tables, indexes, and constraints using SQL client or CLI query tool.
- **Key Understanding Question:** *Why should production database changes always be managed via scripted migrations rather than `Database.EnsureCreated()`?*
- **Deliverable:** Working Docker SQL Server container and verified initial database migration.

---

### Day 6: Project Creation & Retrieval Slices
- **Micro-Objective:** Implement end-to-end vertical slices for creating and retrieving projects.
- **Micro-Tasks:**
  1. *Task 6.1 (DTOs):* Create `CreateProjectRequest`, `ProjectResponse`, and `ProjectDetailsResponse`.
  2. *Task 6.2 (Application Service):* Implement `CreateProjectUseCase` with date range validation (`StartDateUtc <= EndDateUtc`).
  3. *Task 6.3 (Controller):* Add `ProjectsController` with `POST /api/v1/projects` (returning `201 Created` + `Location` header) and `GET /api/v1/projects/{id}`.
  4. *Task 6.4 (FluentValidation):* Add `CreateProjectRequestValidator` rejecting empty names and invalid dates.
- **Verification & Testing:**
  - Send POST request with valid payload -> verify `201 Created` and check DB record.
  - Send POST request with `StartDate > EndDate` -> verify `400 Bad Request` with structured validation errors.
  - Send GET for nonexistent ID -> verify `404 Not Found`.
- **Key Understanding Question:** *Why must we return dedicated DTOs rather than exposing the EF Core `Project` entity directly to the client?*
- **Deliverable:** Validated, working Project creation and retrieval endpoints.

---

### Day 7: Project Updates & Membership Management
- **Micro-Objective:** Implement project update and membership management with duplicate prevention.
- **Micro-Tasks:**
  1. *Task 7.1 (Project Update):* Implement `PUT /api/v1/projects/{id}` updating name, description, and status.
  2. *Task 7.2 (Add Member):* Implement `POST /api/v1/projects/{id}/members` checking user existence and project role.
  3. *Task 7.3 (Remove Member Safeguard):* Implement `DELETE /api/v1/projects/{id}/members/{userId}` with safety check (cannot remove if active tasks exist).
  4. *Task 7.4 (List & Pagination):* Implement `GET /api/v1/projects` with `page`, `pageSize`, and status filters.
- **Verification & Testing:**
  - Add Member A to Project 1 -> verify `200 OK`.
  - Add Member A to Project 1 again -> verify `409 Conflict` (unique constraint honored).
  - Request page 1 with pageSize 5 -> verify pagination metadata (`totalCount`, `page`, `totalPages`).
- **Key Understanding Question:** *How does a composite database index `(ProjectId, UserId)` prevent race-condition duplicates during concurrent member additions?*
- **Deliverable:** Project update, membership add/remove, and paginated listing endpoints.

---

### Day 8: Project Module Review & Automated Test Suite
- **Micro-Objective:** Write comprehensive unit and integration tests to solidify the Projects module before moving on.
- **Micro-Tasks:**
  1. *Task 8.1 (Unit Tests):* Create `TaskFlow.UnitTests` testing project date logic, membership invariants, and FluentValidators.
  2. *Task 8.2 (Integration Tests):* Create `TaskFlow.IntegrationTests` using `WebApplicationFactory` and `Respawn` or test database.
  3. *Task 8.3 (Negative Tests):* Cover not-found IDs, duplicate members, and malformed request bodies.
  4. *Task 8.4 (Code Review):* Inspect code for layer leakages (ensure Controllers contain no LINQ or SQL queries).
- **Verification & Testing:**
  - Execute `dotnet test` -> Ensure 100% test pass rate.
- **Key Understanding Question:** *What belongs in a unit test versus what requires a full integration test with a test database?*
- **Deliverable:** Fully tested Projects module with passing unit and integration suites.

---

## 📅 Phase 3: Task Management Core (Days 9–15)

### Day 9: Task Schema, Relationships & Concurrency Tokens
- **Micro-Objective:** Model `TaskItem`, `TaskComment`, and `TaskActivity` with parent-child support and rowversion.
- **Micro-Tasks:**
  1. *Task 9.1 (Entities):* Create `TaskItem`, `TaskComment`, `TaskActivity`, and enums `TaskStatus`, `TaskPriority`, `TaskActivityType`.
  2. *Task 9.2 (Relationships):* Configure Foreign Keys: `ProjectId -> Project`, `ParentTaskId -> TaskItem` (nullable, `OnDelete(DeleteBehavior.Restrict)`).
  3. *Task 9.3 (Concurrency Token):* Add `RowVersion` (`byte[]` / `IsRowVersion()`) to `TaskItem`.
  4. *Task 9.4 (Indexes):* Add database indexes on `ProjectId`, `AssigneeUserId`, `Status`, `DueDateUtc`, and `ParentTaskId`.
  5. *Task 9.5 (Migration):* Run EF Core migration `Add_Tasks_Schema` and inspect generated SQL schema.
- **Verification & Testing:**
  - Inspect generated migration SQL: verify foreign key constraints and index creation.
  - Verify `ParentTaskId` delete behavior does NOT cascade delete to prevent accidental tree deletion.
- **Key Understanding Question:** *Why is `DeleteBehavior.Restrict` safer than `DeleteBehavior.Cascade` on self-referential or parent-child task relationships?*
- **Deliverable:** Task schema migration applied to SQL Server with verified constraints and indexes.

---

### Day 10: Task Creation & Contextual Detail Retrieval
- **Micro-Objective:** Implement create task endpoint and task detail query with parent/project summaries.
- **Micro-Tasks:**
  1. *Task 10.1 (DTOs):* Create `CreateTaskRequest`, `TaskResponse`, and `TaskDetailResponse` (with `ParentTaskSummary` and `ProjectSummary`).
  2. *Task 10.2 (Create Task):* Implement `POST /api/v1/projects/{projectId}/tasks` validating project existence and default status `ToDo`.
  3. *Task 10.3 (Task Detail Query):* Implement `GET /api/v1/tasks/{taskId}` using optimized LINQ `.Select()` projection.
  4. *Task 10.4 (Audit Log Record):* Create `TaskActivity` entry on task creation (`ActivityType = TaskCreated`).
- **Verification & Testing:**
  - Create task under Project A -> verify `201 Created` and `TaskActivity` record created.
  - Fetch task by ID -> verify parent and project metadata are accurately populated.
  - Check SQL query log to ensure no N+1 query problem occurred.
- **Key Understanding Question:** *Why should read endpoints project directly via `.Select()` into DTOs instead of calling `.Include()` on the entire entity graph?*
- **Deliverable:** Task creation and contextual detail retrieval endpoints.

---

### Day 11: Subtasks, Hierarchy Validation & Cycle Prevention
- **Micro-Objective:** Implement subtask creation with cycle prevention and hierarchy depth rules.
- **Micro-Tasks:**
  1. *Task 11.1 (Create Subtask):* Implement `POST /api/v1/tasks/{taskId}/subtasks`.
  2. *Task 11.2 (Project Match Validation):* Verify parent task belongs to the identical `ProjectId` specified.
  3. *Task 11.3 (Cycle Detection):* Implement cycle check ensuring a task cannot become its own ancestor (`TaskId != ParentTaskId` and ancestor chain validation).
  4. *Task 11.4 (Children Listing):* Implement `GET /api/v1/tasks/{taskId}/children`.
- **Verification & Testing:**
  - Attempt to set Task A's parent as Task A -> Verify `400 Bad Request`.
  - Create valid child task -> Verify child links to parent and shares project ID.
  - Test setting parent from a different project -> Verify rejection.
- **Key Understanding Question:** *What data structure or query strategy best detects circular dependencies in hierarchical data models?*
- **Deliverable:** Subtask hierarchy management with cycle detection tests.

---

### Day 12: Controlled Task Assignment & Reassignment
- **Micro-Objective:** Implement task assignment as an audited, permission-bounded operation.
- **Micro-Tasks:**
  1. *Task 12.1 (DTO & Validator):* Create `AssignTaskRequest` (`AssigneeUserId`).
  2. *Task 12.2 (Membership Guard):* Validate that `AssigneeUserId` is an active member of the task's project.
  3. *Task 12.3 (Assignment Use Case):* Implement `POST /api/v1/tasks/{taskId}/assign`.
  4. *Task 12.4 (Activity Recording):* Record `TaskActivity` with `OldValue = previousAssignee` and `NewValue = newAssignee`.
- **Verification & Testing:**
  - Assign task to a user who is NOT a project member -> Verify `400 Bad Request` or `422 Unprocessable`.
  - Assign task to a valid member -> Verify `200 OK` and inspect `TaskActivity` row.
  - Reassign task -> Verify both old and new assignee IDs are captured in audit.
- **Key Understanding Question:** *Why should assignment be an explicit endpoint (`/assign`) rather than allowing clients to update `AssigneeUserId` via a general PUT?*
- **Deliverable:** Controlled task assignment endpoint with membership checks and audit trail.

---

### Day 13: Task Status Workflow & State Machine Enforcement
- **Micro-Objective:** Implement dedicated PATCH status endpoint with domain-driven state transition checks and optimistic concurrency.
- **Micro-Tasks:**
  1. *Task 13.1 (State Machine Logic):* Implement `CanTransitionTo(currentStatus, targetStatus)` domain method.
  2. *Task 13.2 (Status Endpoint):* Implement `PATCH /api/v1/tasks/{taskId}/status` taking `targetStatus` and `rowVersion`.
  3. *Task 13.3 (Concurrency Handling):* Catch `DbUpdateConcurrencyException` and return `409 Conflict`.
  4. *Task 13.4 (Activity Audit):* Log status change in `TaskActivity` with old and new status values.
- **Verification & Testing:**
  - Attempt invalid transition (e.g. `Done` directly to `InProgress` if not permitted) -> Expect `400 Bad Request`.
  - Concurrent simulation: Simulate two simultaneous status updates with the same rowversion -> Verify second request returns `409 Conflict`.
- **Key Understanding Question:** *Why must the state machine be enforced on the backend even if the React UI hides invalid action buttons?*
- **Deliverable:** Robust status transition endpoint with concurrency conflict handling.

---

### Day 14: Task Comments & Activity Timeline
- **Micro-Objective:** Implement task collaboration through comments and an ordered activity timeline.
- **Micro-Tasks:**
  1. *Task 14.1 (Comment DTOs & Endpoint):* Implement `POST /api/v1/tasks/{taskId}/comments` and `GET /api/v1/tasks/{taskId}/comments`.
  2. *Task 14.2 (Sanitization):* Validate comment body (not empty, max length, sanitize against XSS).
  3. *Task 14.3 (Activity Timeline Endpoint):* Implement `GET /api/v1/tasks/{taskId}/activity` returning activities ordered descending by `CreatedAtUtc`.
  4. *Task 14.4 (Correlation):* Verify user identity is recorded against comment author and activity actor.
- **Verification & Testing:**
  - Post comment -> Retrieve comments list -> verify author and timestamps match.
  - Perform status change, reassignment, and comment -> Check activity timeline contains chronological records.
- **Key Understanding Question:** *What is the fundamental architectural difference between a user comment and an audit/activity event?*
- **Deliverable:** Comments and activity timeline endpoints with test coverage.

---

### Day 15: Task Queues, Filtering, Sorting & Pagination
- **Micro-Objective:** Build optimized list queries for `My Tasks` and project tasks with strict query limits.
- **Micro-Tasks:**
  1. *Task 15.1 (My Tasks Endpoint):* Implement `GET /api/v1/tasks/my` filtering by current user's ID.
  2. *Task 15.2 (Project Tasks Endpoint):* Implement `GET /api/v1/tasks` with filters: `projectId`, `status`, `priority`, `dueDateFrom`, `dueDateTo`.
  3. *Task 15.3 (Sort Allowlists):* Implement dynamic sorting validating field names against an allowlist (`dueDate`, `createdAt`, `priority`).
  4. *Task 15.4 (Bounded Pagination):* Enforce max `pageSize = 50` to protect database performance.
- **Verification & Testing:**
  - Test pagination with 60 records -> Verify pages 1 and 2 return expected partitions.
  - Test invalid sort column `sortBy=Password` -> Expect `400 Bad Request` (allowlist enforcement).
  - Inspect EF Core SQL logging to verify query executes single indexed SELECT without in-memory evaluation.
- **Key Understanding Question:** *What catastrophic database behavior occurs if pagination is omitted or unbounded in an enterprise application?*
- **Deliverable:** Performant, filterable, sorted, and paginated task list endpoints.

---

## 📅 Phase 4: Quality, Files & Operational Foundations (Days 16–20)

### Day 16: Secure File Attachments (Upload & Download)
- **Micro-Objective:** Implement file attachment handling with metadata in SQL and file storage abstraction.
- **Micro-Tasks:**
  1. *Task 16.1 (Storage Abstraction):* Define `IFileStorageService` with `SaveAsync`, `GetAsync`, and `DeleteAsync`.
  2. *Task 16.2 (Local Storage Provider):* Implement `LocalFileStorageService` storing files under sanitized GUID storage keys.
  3. *Task 16.3 (Upload Endpoint):* Implement `POST /api/v1/tasks/{taskId}/attachments` with multipart upload.
  4. *Task 16.4 (Security Guards):* Validate file extension allowlist (`.pdf`, `.png`, `.jpg`, `.docx`), MIME type, and max size (e.g. 10MB).
  5. *Task 16.5 (Download Endpoint):* Implement `GET /api/v1/attachments/{attachmentId}/download` returning file stream with authorization check.
- **Verification & Testing:**
  - Upload `.exe` or disallowed extension -> Expect `400 Bad Request`.
  - Upload file exceeding max size -> Expect `400 Bad Request`.
  - Download valid attachment -> Verify content matches byte-for-byte and original filename is served.
- **Key Understanding Question:** *Why should user-provided file names never be used directly as disk paths or storage keys?*
- **Deliverable:** Secure file attachment upload and download endpoints.

---

### Day 17: Standardized Validation & Global Error Pipeline
- **Micro-Objective:** Unify validation with FluentValidation and establish global RFC 7807 ProblemDetails middleware.
- **Micro-Tasks:**
  1. *Task 17.1 (FluentValidation Pipeline):* Register FluentValidation filters across all API endpoints automatically.
  2. *Task 17.2 (Exception Middleware):* Implement global `ExceptionHandlingMiddleware` or .NET 10 `IExceptionHandler`.
  3. *Task 17.3 (Exception Mapping):* Map domain exceptions to HTTP codes:
     - `ValidationException` -> `400 Bad Request`
     - `NotFoundException` -> `404 Not Found`
     - `DomainConflictException` / `DbUpdateConcurrencyException` -> `409 Conflict`
     - `ForbiddenAccessException` -> `403 Forbidden`
  4. *Task 17.4 (Production Redaction):* Ensure stack traces are hidden in production environments.
- **Verification & Testing:**
  - Trigger deliberate unhandled exception in test -> Verify standard ProblemDetails response with `traceId`.
  - Confirm error response body contains zero raw stack trace strings when `ASPNETCORE_ENVIRONMENT=Production`.
- **Key Understanding Question:** *What is the difference between input validation (format/shape) and domain invariant validation?*
- **Deliverable:** Centralized exception handling and unified ProblemDetails error format.

---

### Day 18: Structured Logging, Correlation IDs & Observability
- **Micro-Objective:** Integrate Serilog structured logging, distributed correlation IDs, and deep health checks.
- **Micro-Tasks:**
  1. *Task 18.1 (Serilog Setup):* Configure Serilog with structured console and rolling file sinks.
  2. *Task 18.2 (Correlation Middleware):* Add `CorrelationIdMiddleware` reading or generating `X-Correlation-Id` header and pushing to Serilog `LogContext`.
  3. *Task 18.3 (Data Masking):* Configure log enrichers and filters to ensure passwords, tokens, and authorization headers are never logged.
  4. *Task 18.4 (Health Checks):* Register EF Core SQL Server health checks under `/health/ready` and liveness under `/health/live`.
- **Verification & Testing:**
  - Call API with header `X-Correlation-Id: test-123` -> Check logs and response header for `test-123`.
  - Inspect log files to confirm structured JSON format without credential leaks.
  - Stop SQL Server container -> Verify `/health/ready` returns `503 Service Unavailable`.
- **Key Understanding Question:** *How does a correlation ID enable tracking an issue across HTTP APIs, database updates, and async workers?*
- **Deliverable:** Observability pipeline with structured logs, correlation tracking, and health checks.

---

### Day 19: Comprehensive Integration Testing & Concurrency Proving
- **Micro-Objective:** Expand automated test coverage for critical paths and explicitly verify concurrent update handling.
- **Micro-Tasks:**
  1. *Task 19.1 (Test Fixture):* Set up isolated test database (via Docker or Testcontainers) for clean test runs.
  2. *Task 19.2 (Workflow Tests):* Write end-to-end integration test: Create Project -> Add Member -> Create Task -> Assign -> Progress Status -> Verify Activity.
  3. *Task 19.3 (Concurrency Proving Test):* Write automated concurrency test spawning parallel HTTP PATCH requests to verify `409 Conflict` handling.
  4. *Task 19.4 (Coverage Audit):* Audit test pass results and verify coverage across application rules.
- **Verification & Testing:**
  - Run test suite: `dotnet test --logger "console;verbosity=detailed"`.
  - Verify concurrency test reliably passes and catches rowversion mismatch.
- **Key Understanding Question:** *Why are integration tests against a real SQL Server instance necessary rather than relying solely on in-memory EF Core mocks?*
- **Deliverable:** Automated integration test suite covering end-to-end workflows and concurrency.

---

### Day 20: Clean Architecture Refactoring (Vertical Slice)
- **Micro-Objective:** Refactor the Task Status workflow into strict Clean Architecture layers to evaluate before/after clarity.
- **Micro-Tasks:**
  1. *Task 20.1 (Boundary Check):* Ensure Domain contains only pure POCOs and business rules (zero EF Core or ASP.NET dependencies).
  2. *Task 20.2 (Use Case Isolation):* Isolate `UpdateTaskStatusCommand` and handler in `Tasks.Application`.
  3. *Task 20.3 (Infrastructure Separation):* Keep EF Core repositories/configurations strictly in `Tasks.Infrastructure`.
  4. *Task 20.4 (Dependency Direction Audit):* Verify project references enforce inward dependency flow.
- **Verification & Testing:**
  - Check `Tasks.Domain.csproj`: Confirm zero external framework package references.
  - Re-run all existing integration tests to ensure refactoring introduced no regression.
- **Key Understanding Question:** *Can the `Tasks.Domain` project compile in isolation without any reference to EF Core or ASP.NET Core?*
- **Deliverable:** Fully refactored, cleanly decoupled task status vertical slice.

---

## 📅 Phase 5: Authentication, Authorization & Event Messaging (Days 21–26)

### Day 21: Identity Foundation & Security Design
- **Micro-Objective:** Configure ASP.NET Core Identity with SQL Server persistence and seed roles.
- **Micro-Tasks:**
  1. *Task 21.1 (Identity DbContext):* Configure Identity in `Identity.Infrastructure` using custom `ApplicationUser` entity.
  2. *Task 21.2 (Role Seeding):* Create database seed for default roles: `Admin`, `ProjectManager`, `Employee`.
  3. *Task 21.3 (Admin Account Seed):* Implement secure development Admin account provisioning with strong password validation.
  4. *Task 21.4 (Security Policies):* Document password complexity, lockout settings, and token lifecycle in `docs/security.md`.
- **Verification & Testing:**
  - Execute migration: `Add_Identity_Tables`.
  - Verify `AspNetUsers`, `AspNetRoles`, and `AspNetUserRoles` tables exist in database.
  - Verify password hash stored is salted (PBKDF2/Argon2) and plain text never appears anywhere.
- **Key Understanding Question:** *Why must developer seeds avoid hardcoded plain passwords in checked-in source files?*
- **Deliverable:** Identity tables migrated with seeded roles and secure admin bootstrapping.

---

### Day 22: JWT Authentication Pipeline & Token Issuance
- **Micro-Objective:** Implement login endpoint issuing signed JWT access tokens with claims.
- **Micro-Tasks:**
  1. *Task 22.1 (JWT Configuration):* Configure JWT Bearer options (Issuer, Audience, Secret Key from user-secrets).
  2. *Task 22.2 (Login Endpoint):* Implement `POST /api/v1/auth/login` validating credentials and returning JWT token with claims (`sub`, `email`, `role`).
  3. *Task 22.3 (Auth Pipeline):* Register `app.UseAuthentication()` and `app.UseAuthorization()` in correct middleware order.
  4. *Task 22.4 (Endpoint Protection):* Add `[Authorize]` attribute to Projects and Tasks controllers.
- **Verification & Testing:**
  - Call protected endpoint without token -> Expect `401 Unauthorized`.
  - Call `/auth/login` with valid credentials -> Receive JWT.
  - Call protected endpoint with `Bearer <token>` -> Expect `200 OK`.
  - Call with forged or expired token -> Expect `401 Unauthorized`.
- **Key Understanding Question:** *What is the exact distinction between Authentication (Who are you?) and Authorization (What are you allowed to do?)?*
- **Deliverable:** Working JWT authentication issuance and verification pipeline.

---

### Day 23: Role & Resource-Based Authorization
- **Micro-Objective:** Enforce role boundaries and resource-level permissions (e.g. Project Manager owns project, Employee owns task).
- **Micro-Tasks:**
  1. *Task 23.1 (Role Policies):* Define policies: `RequireAdmin`, `RequireProjectManager`, `RequireEmployee`.
  2. *Task 23.2 (Resource Handlers):* Implement custom `IAuthorizationHandler` for project and task access:
     - PM can only modify projects they belong to / manage.
     - Employee can only update status for tasks assigned to them.
  3. *Task 23.3 (Horizontal Privilege Tests):* Add automated tests verifying Employee B cannot update Employee A's task.
  4. *Task 23.4 (Admin Override):* Grant Admin full access with audited logging.
- **Verification & Testing:**
  - Employee A attempts to update status on Employee B's assigned task -> Expect `403 Forbidden`.
  - Non-member PM attempts to create task in Project X -> Expect `403 Forbidden`.
- **Key Understanding Question:** *Why is a simple role check like `[Authorize(Roles = "Employee")]` dangerously insufficient for multi-project task management?*
- **Deliverable:** Granular resource-based authorization handlers and security tests.

---

### Day 24: Transactional Outbox Pattern & Event Publishing
- **Micro-Objective:** Implement the Transactional Outbox pattern to reliably capture business events.
- **Micro-Tasks:**
  1. *Task 24.1 (Event Definitions):* Define domain integration events: `TaskAssignedEvent`, `TaskStatusChangedEvent`.
  2. *Task 24.2 (Outbox Schema):* Create `NotificationOutbox` table (`Id`, `EventType`, `Payload`, `OccurredAtUtc`, `ProcessedAtUtc`, `RetryCount`).
  3. *Task 24.3 (Atomic Commit):* In task status and assignment use cases, write the outbox record inside the *same* database transaction as the entity update.
  4. *Task 24.4 (Outbox Worker):* Implement a `BackgroundService` polling unprocessed outbox messages in batches.
- **Verification & Testing:**
  - Perform status change -> Query database -> Verify both `TaskItem` and `NotificationOutbox` rows exist with identical transaction timestamps.
  - Simulate DB transaction rollback -> Verify no orphaned outbox record is persisted.
- **Key Understanding Question:** *What dual-write failure mode occurs if you publish directly to RabbitMQ before or after saving to SQL Server without an outbox?*
- **Deliverable:** Outbox table migration, transactional saving, and background poller scaffold.

---

### Day 25: RabbitMQ Integration & Background Email Worker
- **Micro-Objective:** Connect RabbitMQ via Docker Compose, publish outbox events, and consume messages in a background worker.
- **Micro-Tasks:**
  1. *Task 25.1 (RabbitMQ Compose):* Add RabbitMQ (`rabbitmq:3-management`) to `docker-compose.yml`.
  2. *Task 25.2 (Publisher):* Connect Outbox background worker to publish messages to a durable RabbitMQ topic exchange.
  3. *Task 25.3 (Email Abstraction):* Define `IEmailSender` and implement `DevelopmentEmailSender` (logging email details or using Mailpit/smtp4dev).
  4. *Task 25.4 (Consumer Worker):* Implement `RabbitMQConsumerService` listening on durable queue, deserializing events, and calling `IEmailSender`.
  5. *Task 25.5 (Ack/Nack):* Implement explicit message acknowledgements (`BasicAck` / `BasicNack`).
- **Verification & Testing:**
  - Assign task -> Watch outbox worker publish -> Watch consumer log received message -> Verify email delivery logged.
  - Check RabbitMQ Management UI (`http://localhost:15672`) for queues, exchange bindings, and message rates.
- **Key Understanding Question:** *Why should an API endpoint never block waiting for an external SMTP server to send an email?*
- **Deliverable:** End-to-end asynchronous event delivery from Outbox to RabbitMQ to Email Consumer.

---

### Day 26: Message Resiliency, Idempotency & Dead-Letter Queues
- **Micro-Objective:** Build resilience against transient broker errors, implement idempotent consumers, and handle poison messages.
- **Micro-Tasks:**
  1. *Task 26.1 (Idempotency Guard):* Implement consumer deduplication table (`ProcessedMessages`) to ignore duplicate event IDs.
  2. *Task 26.2 (Retry & Backoff):* Implement exponential backoff for transient delivery failures.
  3. *Task 26.3 (Dead-Letter Queue):* Configure RabbitMQ Dead-Letter Exchange (`DLX`) for messages exceeding maximum retries.
  4. *Task 26.4 (Resilience Tests):* Simulate consumer failure and test dead-letter routing.
- **Verification & Testing:**
  - Deliver identical event ID twice -> Verify second event is recognized as duplicate and acknowledged without resending email.
  - Cause intentional exception in email sender -> Verify message moves to DLQ after specified retry threshold.
- **Key Understanding Question:** *Does RabbitMQ guarantee exactly-once message delivery? How do we handle duplicate delivery in practice?*
- **Deliverable:** Hardened message processing pipeline with deduplication and DLQ routing.

---

## 📅 Phase 6: React Client, Integration Pass & Release Readiness (Days 27–30)

### Day 27: React Shell, TypeScript API Client & Authentication
- **Micro-Objective:** Bootstrap React + TypeScript SPA, set up API client with interceptors, and build role-aware navigation.
- **Micro-Tasks:**
  1. *Task 27.1 (Scaffold):* Initialize React + TypeScript application with Vite.
  2. *Task 27.2 (API Client):* Configure Axios or Fetch wrapper with base URL, JWT authorization header injection, and 401 response interceptor.
  3. *Task 27.3 (Auth Context):* Build `AuthContext` managing login state, decoded role claims, and logout.
  4. *Task 27.4 (Role Navigation):* Create protected route guards and navigation displaying links based on role (`Admin`, `ProjectManager`, `Employee`).
- **Verification & Testing:**
  - Login as Employee -> Confirm UI navigation displays only Employee routes.
  - Login as Admin -> Confirm Admin panel link is visible.
  - Trigger token expiration -> Verify client catches 401 and cleanly redirects to login.
- **Key Understanding Question:** *Why does frontend role-based routing provide user experience convenience rather than actual security?*
- **Deliverable:** React application shell with authentication and role-aware navigation guards.

---

### Day 28: Employee & Manager Operational Workspaces
- **Micro-Objective:** Build the core operational screens for Employees and Project Managers.
- **Micro-Tasks:**
  1. *Task 28.1 (Employee My Tasks):* Build `My Tasks` view with status badges, priority markers, and filter controls.
  2. *Task 28.2 (Task Detail Modal/Page):* Display project context, parent task breadcrumb, subtasks list, and activity timeline.
  3. *Task 28.3 (Status & Comments):* Implement status update buttons (valid transitions only) and comment submission box.
  4. *Task 28.4 (Attachments UI):* Add attachment upload with file type/size validation and download links.
  5. *Task 28.5 (PM Workspace):* Build Project Manager screens: Project List/Detail, Member Management, Create Task/Subtask, and Task Assignment.
- **Verification & Testing:**
  - Log in as Employee: Move assigned task from `ToDo` to `InProgress`, add comment, upload file -> Confirm real-time UI update.
  - Log in as PM: Create project, add Employee, create and assign task -> Confirm Employee sees it immediately in `My Tasks`.
- **Key Understanding Question:** *How should UI handle concurrent conflict responses (409 Conflict) from the API when another user modifies the task simultaneously?*
- **Deliverable:** Functional Employee and Project Manager front-end interfaces.

---

### Day 29: Admin Dashboard & End-to-End Verification Pass
- **Micro-Objective:** Build Admin overview, audit search, and execute end-to-end verification of all three user journeys.
- **Micro-Tasks:**
  1. *Task 29.1 (Admin Views):* Build User Management table, Project Overview, and system-wide Audit/Activity log viewer.
  2. *Task 29.2 (Metrics Summary):* Implement dashboard summary cards: Open Tasks, Blocked Tasks, Overdue Tasks, Completed Tasks.
  3. *Task 29.3 (Full E2E Run):*
     - Admin creates PM and Employee.
     - PM creates project, adds Employee, creates parent & subtask, assigns child.
     - Employee views task, changes status to `InProgress`, uploads attachment, adds comment.
     - PM verifies activity feed.
     - Background consumer sends assignment and status update notification emails.
  4. *Task 29.4 (Defect Pass):* Resolve any API/UI contract mismatches and formatting inconsistencies.
- **Verification & Testing:**
  - Complete full demo checklist without errors or unhandled UI exceptions.
  - Verify activity timeline captures all actors correctly.
- **Key Understanding Question:** *Which dashboard statistics should be queried live from SQL Server versus pre-aggregated or cached?*
- **Deliverable:** Admin dashboard views and verified end-to-end system flow.

---

### Day 30: Release Packaging, Documentation & Senior Architecture Review
- **Micro-Objective:** Package the entire system with Docker Compose, finalize documentation, and document technical trade-offs.
- **Micro-Tasks:**
  1. *Task 30.1 (Docker Compose Finalization):* Ensure `docker-compose.yml` launches SQL Server, RabbitMQ, and optionally Mailpit with one command.
  2. *Task 30.2 (Local Setup Guide):* Document exact prerequisites, migration steps, default credentials, and seed data instructions in `README.md`.
  3. *Task 30.3 (Decision Log Finalization):* Complete `docs/decision-log.md` detailing:
     - Modular Monolith vs Microservices.
     - Outbox pattern vs Direct RabbitMQ publish.
     - Identity + JWT vs third-party auth providers.
     - Optimistic Concurrency vs Pessimistic Locking.
  4. *Task 30.4 (Future Backlog):* Document next-phase roadmap (multi-tenancy, Redis caching, full CI/CD pipeline).
- **Verification & Testing:**
  - Clone repo in clean directory or test on another machine: Follow `README.md` step-by-step to confirm startup works out-of-the-box.
  - Run full automated test suite: `dotnet test` -> All green.
- **Key Understanding Question:** *Can you trace and explain a complete request from HTTP invocation -> DB transaction -> Outbox insert -> RabbitMQ publish -> Worker consume -> Email delivery?*
- **Deliverable:** Complete, production-ready repository with Docker orchestration, test suite, and architectural documentation.

---

## 🏆 Daily Progress Tracking Template
When completing each day, update this progress tracker:

| Day | Topic | Status | Tests Passing | Decision Logged | Signed Off |
|:---:|:---|:---:|:---:|:---:|:---:|
| 1 | Requirements & Journeys | ✅ Done | N/A (Doc) | [x] | [x] |
| 2 | Domain Model & State Machine | ✅ Done | N/A (Doc) | [x] | [x] |
| 3 | Architecture & API Contracts | ✅ Done | N/A (Doc) | [x] | [x] |
| 4 | Scaffold & Health Endpoints | ✅ Done | [x] | [x] | [x] |
| 5 | SQL Server & EF Core 10 | ✅ Done | [x] | [x] | [x] |
| 6 | Project Creation & Retrieval | ✅ Done | [x] | [x] | [x] |
| 7 | Project Updates & Membership | ⬜ Pending | [ ] | [ ] | [ ] |
| 8 | Project Module Tests & Review | ⬜ Pending | [ ] | [ ] | [ ] |
| 9 | Task Schema & Relationships | ⬜ Pending | [ ] | [ ] | [ ] |
| 10 | Create & Detail Tasks | ⬜ Pending | [ ] | [ ] | [ ] |
| 11 | Subtasks & Hierarchy Cycles | ⬜ Pending | [ ] | [ ] | [ ] |
| 12 | Task Assignment & Auditing | ⬜ Pending | [ ] | [ ] | [ ] |
| 13 | Status State Machine & 409 | ⬜ Pending | [ ] | [ ] | [ ] |
| 14 | Comments & Activity Timeline | ⬜ Pending | [ ] | [ ] | [ ] |
| 15 | Task Lists, Filters & Paging | ⬜ Pending | [ ] | [ ] | [ ] |
| 16 | File Attachments (Local) | ⬜ Pending | [ ] | [ ] | [ ] |
| 17 | Validation & ProblemDetails | ⬜ Pending | [ ] | [ ] | [ ] |
| 18 | Structured Logging & Tracing | ⬜ Pending | [ ] | [ ] | [ ] |
| 19 | Concurrency & E2E Tests | ⬜ Pending | [ ] | [ ] | [ ] |
| 20 | Clean Architecture Refactor | ⬜ Pending | [ ] | [ ] | [ ] |
| 21 | Identity Design & Seed Roles | ⬜ Pending | [ ] | [ ] | [ ] |
| 22 | JWT Auth & Pipeline Security | ⬜ Pending | [ ] | [ ] | [ ] |
| 23 | Resource-Based Authorization | ⬜ Pending | [ ] | [ ] | [ ] |
| 24 | Transactional Outbox Pattern | ⬜ Pending | [ ] | [ ] | [ ] |
| 25 | RabbitMQ & Email Consumer | ⬜ Pending | [ ] | [ ] | [ ] |
| 26 | Idempotency & Dead-Letter Q | ⬜ Pending | [ ] | [ ] | [ ] |
| 27 | React Shell & Auth Guards | ⬜ Pending | [ ] | [ ] | [ ] |
| 28 | Employee & Manager Workspaces | ⬜ Pending | [ ] | [ ] | [ ] |
| 29 | Admin Dashboard & Full E2E | ⬜ Pending | [ ] | [ ] | [ ] |
| 30 | Docker Packaging & Tech Review | ⬜ Pending | [ ] | [ ] | [ ] |
