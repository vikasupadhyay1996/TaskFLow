# TaskFlow: Architectural Decision Log (ADR)
**Phase 1 — Day 3 Deliverable**  
**Version:** 1.0.0  
**Scope:** Architectural Decisions, Options Considered, Selected Approaches, and Trade-Offs.

---

## ADR 001: Modular Monolith vs. Microservices Architecture

* **Date:** 2026-11-24
* **Status:** Accepted
* **Context:**
  TaskFlow is a multi-role company task management system with project, task, file, identity, and notification capabilities. We must decide between a Distributed Microservices architecture and a Modular Monolith.
* **Options Considered:**
  1. *Distributed Microservices:* Separate deployable services for Projects, Tasks, Users, Files, and Notifications with individual databases, service discovery, and gRPC/REST inter-service communication.
  2. *Traditional Monolith (Layered):* Single application with global `Controllers`, `Services`, `Repositories`, and a shared unstructured `DbContext`.
  3. *Modular Monolith (Chosen):* Single deployable application and shared physical SQL Server database, but partitioned into strict, decoupled modules (`Identity`, `Projects`, `Tasks`, `Files`, `Notifications`) with no cross-module database joins.
* **Decision:**
  Adopt a **Modular Monolith**.
* **Rationale & Trade-Offs:**
  - *Benefits:* Dramatically simpler operational overhead (single Docker container, single database to backup and migrate), zero distributed transaction issues (e.g., Two-Phase Commit or complex Sagas), zero inter-service network latency, and easier local development.
  - *Trade-Offs:* Requires strict discipline to prevent developers from directly referencing other modules' internal classes or database tables. Enforced via internal encapsulation and code review.

---

## ADR 002: Direct EF Core DbContext vs. Generic Repository Layer

* **Date:** 2026-11-24
* **Status:** Accepted
* **Context:**
  Many .NET architectures introduce an `IRepository<T>` and `IUnitOfWork` abstraction over Entity Framework Core.
* **Options Considered:**
  1. *Generic Repository Pattern (`IRepository<T>`):* Wrapping `DbContext.Set<T>()` with generic CRUD methods (`GetByIdAsync`, `AddAsync`, `DeleteAsync`).
  2. *Direct EF Core in Use Case Handlers (Chosen):* Use EF Core `DbContext` directly inside Application query/command handlers, configuring domain models via Fluent API.
* **Decision:**
  **Avoid generic repository abstractions.**
* **Rationale & Trade-Offs:**
  - *Benefits:* EF Core's `DbContext` is already an implementation of the Unit of Work pattern, and `DbSet<T>` is already a Repository. Adding a generic repository duplicates EF Core, obscures LINQ `.Select()` projections, prevents compiled queries, and often causes N+1 query problems.
  - *Trade-Offs:* Application handlers have a compile-time dependency on EF Core abstractions. When strict isolation is required (e.g. Clean Architecture Day 20 refactoring), specific tailored repository interfaces (e.g. `ITaskAggregateRepository`) are introduced only where justified.

---

## ADR 003: Asynchronous Notifications via Transactional Outbox Pattern

* **Date:** 2026-11-24
* **Status:** Accepted
* **Context:**
  When a task is assigned or changes status, an email notification must be sent. Directly publishing to RabbitMQ or calling an SMTP server inside the HTTP request introduces dual-write failures and latency.
* **Options Considered:**
  1. *Synchronous SMTP call in Controller:* Block the HTTP thread while talking to external email server.
  2. *Direct RabbitMQ publish during HTTP request:* Commit to SQL Server, then immediately publish to RabbitMQ.
  3. *Transactional Outbox Pattern (Chosen):* Write business entity change and a `NotificationOutbox` record inside the **same** database transaction. A background worker polls outbox records and publishes to RabbitMQ.
* **Decision:**
  Adopt the **Transactional Outbox Pattern** with RabbitMQ.
* **Rationale & Trade-Offs:**
  - *Benefits:* Eliminates dual-write bugs. If RabbitMQ is down, the business update still commits safely, and messages are published automatically once RabbitMQ recovers. The API returns in milliseconds without waiting on external brokers.
  - *Trade-Offs:* Introduces slight eventual consistency (typically < 100ms) and requires an outbox poller background service.

---

## ADR 004: Optimistic Concurrency with RowVersion

* **Date:** 2026-11-24
* **Status:** Accepted
* **Context:**
  Multiple team members (e.g., an employee and a PM) may simultaneously edit the same task (e.g. updating status, due date, or assignment). A "last write wins" policy causes silent data loss.
* **Options Considered:**
  1. *Last Write Wins:* Blindly update whatever row is submitted.
  2. *Pessimistic Locking:* Lock the SQL row during reads until the edit finishes.
  3. *Optimistic Concurrency via `RowVersion` (Chosen):* Add a SQL Server `rowversion` column to `TaskItem`. Validate that the client's version matches the database version before saving.
* **Decision:**
  Adopt **Optimistic Concurrency via `RowVersion`** returning HTTP `409 Conflict`.
* **Rationale & Trade-Offs:**
  - *Benefits:* No database lock contention or thread holding. Scales seamlessly under high read concurrency.
  - *Trade-Offs:* Requires clients to pass `rowVersion` back on mutation requests and handle HTTP `409 Conflict` gracefully in the UI.

---

## ADR 005: ASP.NET Core Identity + JWT Bearer Token Authentication

* **Date:** 2026-11-24
* **Status:** Accepted
* **Context:**
  The system requires secure authentication, password hashing, and role/claims management for `Admin`, `ProjectManager`, and `Employee`.
* **Options Considered:**
  1. *Custom Password Hashing & Cookie Auth:* Hand-rolled BCrypt password tables with session cookies.
  2. *External SaaS Identity (Auth0 / Okta / Azure Entra):* Fully managed external identity.
  3. *ASP.NET Core Identity with JWT Bearer (Chosen):* Battle-tested Identity framework using PBKDF2 hashing, issuing signed JWT tokens with claims.
* **Decision:**
  Adopt **ASP.NET Core Identity with JWT Bearer Tokens**.
* **Rationale & Trade-Offs:**
  - *Benefits:* Industry-standard secure password hashing and account lockout out-of-the-box, with no external subscription costs or internet dependency for local development. Stateless JWT tokens work cleanly across both REST API consumers and the React SPA.
  - *Trade-Offs:* Requires careful handling of JWT token expiration, secret key storage, and revocation.
