# TaskFlow: Product Requirements Document (PRD) & User Journeys
**Phase 1 — Day 1 Deliverable**  
**Version:** 1.0.0  
**Scope:** Core User Roles, Functional Boundaries, Journey Workflows, and Acceptance Criteria.

---

## 1. System Vision & Objective
TaskFlow is a company task and project management system designed to provide transparent, auditable collaboration across engineering and delivery teams. It enforces strict organizational boundaries between project leadership and individual contributors, ensuring that task assignments, progress tracking, file attachments, and status transitions remain synchronized, predictable, and traceable.

---

## 2. Role Capability Matrix & Hard Boundaries

The system enforces three distinct roles. Every user belongs to at least one role.

| Role | Permitted Capabilities | Prohibited Boundaries & Guardrails |
| :--- | :--- | :--- |
| **Admin** | <ul><li>Create, activate, deactivate user accounts.</li><li>Assign global roles (`Admin`, `ProjectManager`, `Employee`).</li><li>View, edit, archive all company projects.</li><li>View system-wide activity, audit logs, and metrics.</li><li>Configure company-wide system settings.</li></ul> | <ul><li>Actions are not anonymous: every administrative override or modification must be permanently audited.</li><li>Cannot bypass database constraints (e.g. cannot assign a task to a non-existent or inactive user).</li></ul> |
| **Project Manager (PM)** | <ul><li>Create new projects and define dates, goals, descriptions.</li><li>Add and remove project members from their managed projects.</li><li>Create parent tasks and child subtasks within their projects.</li><li>Assign and reassign tasks to active project members.</li><li>Set task priorities, due dates, and requirements.</li><li>Monitor team progress, overdue items, and completion metrics.</li><li>Archive projects they own/manage.</li></ul> | <ul><li>**Cannot** manage global user accounts or modify user roles.</li><li>**Cannot** view, modify, or add members to projects they do not own or are not assigned to manage.</li><li>**Cannot** assign tasks to users who are not active members of that specific project.</li></ul> |
| **Employee** | <ul><li>View projects where they hold active membership.</li><li>Access their personal queue via "My Tasks".</li><li>Inspect task details, including parent task context, subtasks, and project summaries.</li><li>Move assigned tasks through allowed status transitions (`ToDo` → `InProgress` → `InReview` → `Done`, or `Blocked`).</li><li>Post comments on accessible tasks.</li><li>Upload permitted attachments and download authorized task files.</li></ul> | <ul><li>**Cannot** create projects or add/remove project members.</li><li>**Cannot** create parent tasks or assign tasks to themselves or other employees.</li><li>**Cannot** modify task status on tasks not assigned to them.</li><li>**Cannot** edit core planning fields: Title, Due Date, or Priority (reserved for PM/Admin).</li><li>**Cannot** access projects or tasks where they are not a member or assignee.</li></ul> |

---

## 3. End-to-End Operational Lifecycle & User Journeys

### Journey 1: User Account Provisioning & Role Assignment (Admin)
```mermaid
sequenceDiagram
    autonumber
    actor Admin
    participant System as TaskFlow API
    participant DB as SQL Server
    Admin->>System: POST /api/v1/admin/users (Name, Email, Role, TempPassword)
    System->>System: Validate unique email & password policy
    System->>DB: Insert User & Assign Identity Role
    System-->>Admin: 201 Created (User Summary, UserId)
```
1. Admin enters user profile (`FirstName`, `LastName`, `Email`, `Role`).
2. System validates that the email is unique and credentials meet password policy standards.
3. System provisions account as `Active` and assigns the designated role.
4. Account is immediately ready for project assignment.

---

### Journey 2: Project Creation & Team Assembly (Project Manager)
```mermaid
sequenceDiagram
    autonumber
    actor PM as Project Manager
    participant System as TaskFlow API
    participant DB as SQL Server
    PM->>System: POST /api/v1/projects (Name, Dates, Description)
    System->>DB: Insert Project (CreatedBy = PM.Id)
    System-->>PM: 201 Created (ProjectId)
    PM->>System: POST /api/v1/projects/{id}/members (UserId, Role=Member)
    System->>System: Check User is Active & Not already member
    System->>DB: Insert ProjectMember (ProjectId, UserId)
    System-->>PM: 200 OK
```
1. Project Manager initiates project creation specifying:
   - Project Name, Description.
   - `StartDateUtc` and `EndDateUtc` (where `StartDateUtc <= EndDateUtc`).
2. System records PM as creator and auto-assigns PM as `Manager` in `ProjectMember`.
3. PM searches active employees and adds them as project members.
4. System enforces uniqueness on `(ProjectId, UserId)`.

---

### Journey 3: Task Breakdown, Hierarchy & Assignment (Project Manager)
```mermaid
sequenceDiagram
    autonumber
    actor PM as Project Manager
    participant System as TaskFlow API
    participant DB as SQL Server
    PM->>System: POST /api/v1/projects/{id}/tasks (Title, Priority, DueDate)
    System->>DB: Insert TaskItem (ParentTaskId = null, Status = ToDo)
    System-->>PM: 201 Created (ParentTaskId)
    PM->>System: POST /api/v1/tasks/{parentTaskId}/subtasks (Title, Priority)
    System->>System: Validate Parent belongs to same Project & no cycle
    System->>DB: Insert Child TaskItem (ParentTaskId = parentTaskId)
    System-->>PM: 201 Created (ChildTaskId)
    PM->>System: POST /api/v1/tasks/{childTaskId}/assign (AssigneeUserId)
    System->>System: Validate Assignee is active member of Project
    System->>DB: Update Assignee + Record TaskActivity
    System-->>PM: 200 OK
```
1. PM creates a high-level parent task under the project.
2. PM decomposes parent task into one or more subtasks.
3. System verifies parent and child share the same `ProjectId` and verifies no circular references exist.
4. PM selects an eligible team member from the project member list and assigns the task.
5. System records `TaskActivity` entry capturing `ActorUserId`, `OldAssignee`, and `NewAssignee`.

---

### Journey 4: Task Execution, Status Progression & Collaboration (Employee)
```mermaid
sequenceDiagram
    autonumber
    actor Emp as Employee
    participant System as TaskFlow API
    participant DB as SQL Server
    Emp->>System: GET /api/v1/tasks/my
    System-->>Emp: 200 OK (List of Assigned Tasks)
    Emp->>System: PATCH /api/v1/tasks/{id}/status (Status=InProgress, RowVersion)
    System->>System: Validate Employee is Assignee & Transition is valid
    System->>DB: Update Status, bump RowVersion, Record TaskActivity
    System-->>Emp: 200 OK
    Emp->>System: POST /api/v1/tasks/{id}/comments (Body)
    System->>DB: Insert TaskComment
    System-->>Emp: 201 Created
```
1. Employee navigates to **My Tasks** dashboard view.
2. Employee inspects assigned item; sees parent task summary and project context.
3. Employee updates status to `InProgress`. System validates that the caller is the assigned employee.
4. If an impediment arises, Employee transitions status to `Blocked` and submits an explanatory comment.
5. System records both the status change and comment in the task's immutable audit history.

---

### Journey 5: Notification Dispatch via Outbox & Message Broker
```mermaid
sequenceDiagram
    autonumber
    participant API as Task API
    participant DB as SQL Server
    participant Worker as Outbox Worker
    participant Broker as RabbitMQ
    participant Consumer as Email Consumer
    API->>DB: BEGIN TRANSACTION
    API->>DB: Update Task Status
    API->>DB: Insert NotificationOutbox (TaskStatusChangedEvent)
    API->>DB: COMMIT TRANSACTION
    Worker->>DB: Poll unprocessed Outbox events
    Worker->>Broker: Publish event to topic exchange
    Worker->>DB: Mark Outbox record as Processed
    Broker->>Consumer: Deliver event message
    Consumer->>Consumer: Idempotency check & dispatch email notification
```
1. Any state-changing event requiring notification (Task Assigned, Status Changed, Comment Added) generates an integration event.
2. The event is written into the `NotificationOutbox` table within the **same** database transaction that updates the business state.
3. A background poller reads pending events, publishes them to a durable RabbitMQ exchange, and marks them processed.
4. An asynchronous email worker consumes the event, checks for idempotency, and delivers an email notification.

---

## 4. Acceptance Criteria (Gherkin Scenarios)

### Scenario 1: Project Manager assigns task to an eligible project member
```gherkin
Feature: Task Assignment
  As a Project Manager
  I want to assign a task to a project member
  So that ownership and accountability are clearly established

  Scenario: Successfully assign task to an active project member
    Given a project "Alpha" exists with manager "Alice"
    And user "Bob" is an active member of project "Alpha"
    And an unassigned task "Design Database Schema" belongs to project "Alpha"
    When "Alice" assigns the task to "Bob"
    Then the task assignee should be updated to "Bob"
    And a TaskActivity record should be created with activity type "TaskAssigned"
    And an outbox notification event "TaskAssignedEvent" should be queued
    And the response status should be 200 OK

  Scenario: Prevent assignment to a non-project member
    Given a project "Alpha" exists with manager "Alice"
    And user "Charlie" exists but is NOT a member of project "Alpha"
    And a task "Design Database Schema" belongs to project "Alpha"
    When "Alice" attempts to assign the task to "Charlie"
    Then the assignment should be rejected
    And the response status should be 400 Bad Request
    And the error detail should state "Assignee must be an active member of the project"
```

### Scenario 2: Employee executes a valid status transition
```gherkin
Feature: Task Status Transition
  As an Employee
  I want to update the status of my assigned task
  So that the team is informed of my progress

  Scenario: Employee transitions task from To Do to In Progress
    Given a task "Build Login Endpoint" is assigned to employee "Bob"
    And the current task status is "ToDo"
    When "Bob" updates the task status to "InProgress"
    Then the task status should become "InProgress"
    And the task RowVersion should be updated
    And a TaskActivity record should be created capturing OldValue "ToDo" and NewValue "InProgress"
    And the response status should be 200 OK

  Scenario: Employee attempts to change status on a task assigned to someone else
    Given a task "Build Login Endpoint" is assigned to employee "Bob"
    When employee "Charlie" attempts to update the task status to "InProgress"
    Then the request should be denied
    And the response status should be 403 Forbidden
    And the task status should remain unchanged
```

### Scenario 3: Prevent circular parent-child task hierarchy
```gherkin
Feature: Subtask Hierarchy Integrity
  As a Project Manager
  I want to create subtasks
  So that work breakdown is structured without infinite cycles

  Scenario: Prevent task from being its own parent
    Given a task "Task 101" exists under project "Alpha"
    When a Project Manager attempts to set the parent of "Task 101" to "Task 101"
    Then the request should be rejected
    And the response status should be 400 Bad Request
    And the error detail should state "A task cannot be its own parent"

  Scenario: Prevent indirect circular ancestry (A -> B -> A)
    Given a parent task "Task A" has a child task "Task B"
    When a Project Manager attempts to set the parent of "Task A" to "Task B"
    Then the request should be rejected
    And the response status should be 400 Bad Request
    And the error detail should state "Circular task hierarchy detected"
```

### Scenario 4: Optimistic concurrency collision during simultaneous status updates
```gherkin
Feature: Task Concurrency Protection
  As the TaskFlow API
  I want to detect simultaneous updates to the same task
  So that silent overwrites and lost updates are prevented

  Scenario: Second update is rejected when RowVersion is stale
    Given task "Task 200" exists with RowVersion "V1" and status "ToDo"
    And User A reads task "Task 200" with RowVersion "V1"
    And User B reads task "Task 200" with RowVersion "V1"
    When User A updates status to "InProgress" with RowVersion "V1"
    Then User A's update succeeds and task RowVersion becomes "V2"
    When User B attempts to update status to "Blocked" with stale RowVersion "V1"
    Then User B's request should be rejected
    And the response status should be 409 Conflict
    And the response body should conform to RFC 7807 ProblemDetails
```

### Scenario 5: Unauthorized file attachment download attempt
```gherkin
Feature: Secure Attachment Access
  As the TaskFlow API
  I want to protect task attachments
  So that sensitive project files cannot be accessed by unauthorized users

  Scenario: Reject download attempt by user not in the project
    Given project "SecretProject" exists with member "Alice"
    And task "Architecture Blueprint" has an attachment with ID "att-99"
    And user "Eve" is an employee who is NOT a member of "SecretProject"
    When "Eve" attempts to download attachment "att-99"
    Then the download should be refused
    And the response status should be 403 Forbidden or 404 Not Found
```
