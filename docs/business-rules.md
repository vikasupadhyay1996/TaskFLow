# TaskFlow: Comprehensive Business Rules & Invariants
**Phase 1 — Day 1 Deliverable**  
**Version:** 1.0.0  
**Scope:** Core Invariants, State Machine Matrix, Relational Constraints, and Edge Case Policies.

---

## 1. Project Boundaries & Membership Invariants

1. **Project Ownership & Creation:**
   - Only users with the global role `Admin` or `ProjectManager` may create projects.
   - The user who creates the project is recorded as `CreatedByUserId` and automatically assigned as a `Manager` in `ProjectMember`.
2. **Project Date Integrity:**
   - If both `StartDateUtc` and `EndDateUtc` are supplied, `StartDateUtc` must be less than or equal to `EndDateUtc`.
   - Projects cannot be updated to have an `EndDateUtc` earlier than their `StartDateUtc`.
3. **Membership Uniqueness:**
   - A user cannot be added to the same project more than once. The database enforces a composite unique constraint on `(ProjectId, UserId)`.
4. **Member Removal Safeguards:**
   - A project member who is currently assigned to one or more active (non-`Done`) tasks cannot be removed from the project without either:
     - Reassigning those active tasks to another valid member, OR
     - Unassigning the member with an explicit confirmation flag.
   - An `Admin` or project manager cannot remove the sole remaining manager of an active project.

---

## 2. Task Invariants & Hierarchy Rules

1. **Single Project Association:**
   - Every task belongs to **exactly one** project (`ProjectId` is NOT NULL).
   - A task cannot be transferred between different projects.
2. **Single Primary Assignee:**
   - In the core implementation, a task has at most **one** primary assignee (`AssigneeUserId` is nullable).
   - If a task is assigned, the assignee **must** be an active user who is also an active member of that task's project.
3. **Parent-Child Project Consistency:**
   - If `ParentTaskId` is populated, both the child task and the parent task **must** belong to the identical `ProjectId`.
4. **Cycle & Depth Prevention:**
   - Self-parenting is prohibited: `TaskId != ParentTaskId`.
   - Circular hierarchy is prohibited: A task cannot have as its parent any of its own direct or indirect descendants.
   - Maximum hierarchy depth is bounded to **2 levels** for the core scope (Parent Task -> Subtask). Deeper nesting is rejected.
5. **Parent Deletion & Archive Behavior:**
   - Deleting a parent task with active subtasks is restricted (`DeleteBehavior.Restrict`). Subtasks must be re-parented or deleted first.
   - When a project is archived or soft-deleted, all associated tasks, subtasks, comments, and attachments are soft-deleted or marked inaccessible in tandem.

---

## 3. Task Status State Machine & Role Permission Matrix

The task workflow supports five explicit statuses:
- `ToDo` (Initial state)
- `InProgress` (Active development/work)
- `InReview` (Verification, code review, or QA)
- `Done` (Completed & accepted)
- `Blocked` (Impediment encountered)

### Permitted Transitions Matrix

| Current Status | Target Status | Permitted Roles | Invariants & Pre-Conditions |
| :--- | :--- | :--- | :--- |
| **ToDo** | `InProgress` | Assignee, PM, Admin | Assignee must be assigned before starting work. |
| **ToDo** | `Blocked` | Assignee, PM, Admin | Reason/comment should be provided. |
| **InProgress** | `InReview` | Assignee, PM, Admin | Core task requirements met. |
| **InProgress** | `Blocked` | Assignee, PM, Admin | Blocking issue encountered. |
| **InProgress** | `ToDo` | Assignee, PM, Admin | Work paused/returned to backlog. |
| **InReview** | `Done` | PM, Admin | Only Project Manager or Admin may accept work as `Done`. |
| **InReview** | `InProgress` | PM, Admin | Review rejected; changes requested. |
| **Blocked** | *Previous Active State* (`ToDo` / `InProgress` / `InReview`) | Assignee, PM, Admin | Impediment resolved. |
| **Done** | `InProgress` | PM, Admin only | Re-opened task. Employee cannot unilaterally re-open a completed task. |

*Note: Any transition not listed above (e.g. `ToDo` -> `Done` directly by an Employee) is strictly invalid and rejected with HTTP `400 Bad Request`.*

---

## 4. Field Mutation Boundaries: Who Can Edit What?

To prevent unauthorized scope tampering, field-level edit permissions are strictly segregated:

| Task Field | Project Manager / Admin | Assigned Employee | Non-Assigned Member |
| :--- | :---: | :---: | :---: |
| **Title & Description** | ✅ Can Edit | ❌ Read Only | ❌ Read Only |
| **Priority (`Low`, `Medium`, `High`, `Urgent`)** | ✅ Can Edit | ❌ Read Only | ❌ Read Only |
| **Due Date (`DueDateUtc`)** | ✅ Can Edit | ❌ Read Only | ❌ Read Only |
| **Assignee (`AssigneeUserId`)** | ✅ Can Assign / Reassign | ❌ Read Only | ❌ Read Only |
| **Status (`Status`)** | ✅ Full control | ✅ Permitted transitions only | ❌ Read Only |
| **Comments** | ✅ Can Post | ✅ Can Post | ✅ Can Post (if project member) |
| **Attachments** | ✅ Can Upload / Remove | ✅ Can Upload | ❌ Read Only |

---

## 5. Audit & Activity Invariants

1. **Immutability of Activity Records:**
   - `TaskActivity` records are strictly append-only. No user (including Admin) can update or delete activity log entries.
2. **Mandatory Audited Actions:**
   - Task Created.
   - Status Changed (`OldValue` -> `NewValue`).
   - Assignee Changed (`OldValue` -> `NewValue`).
   - Due Date Changed (`OldValue` -> `NewValue`).
   - Priority Changed (`OldValue` -> `NewValue`).
3. **Actor Attribution:**
   - Every activity and comment record must store `ActorUserId` / `AuthorUserId` and `CreatedAtUtc` extracted directly from the verified authentication token, never from client request body payloads.

---

## 6. Attachment & File Storage Invariants

1. **Storage Separation:**
   - Raw binary bytes are never stored directly in SQL Server tables.
   - Files are stored in secure local filesystem storage (behind `IFileStorageService`) with randomly generated GUID storage keys (`{guid}.dat`).
   - Only metadata (`OriginalFileName`, `StorageKey`, `ContentType`, `SizeBytes`, `UploadedByUserId`, `UploadedAtUtc`) is stored in SQL Server.
2. **File Validation Allowlist:**
   - Allowed extensions: `.pdf`, `.png`, `.jpg`, `.jpeg`, `.docx`, `.xlsx`, `.txt`, `.zip`.
   - Prohibited extensions: Executable or script extensions (`.exe`, `.dll`, `.bat`, `.ps1`, `.sh`, `.js`, `.vbs`, etc.).
   - Maximum single file size: 10 MB.
3. **Download Authorization:**
   - File downloads must pass through an authorized API streaming endpoint that validates the user has active membership in the task's project before streaming bytes.

---

## 7. Operational Edge Cases & Defenses

| Edge Case | Potential Vulnerability / Failure Mode | Enforced Policy & Defense |
| :--- | :--- | :--- |
| **Concurrent Status Updates** | Two users modify the same task at the same second; second user overwrites first without seeing update. | Optimistic Concurrency via `RowVersion` (`byte[]`). If version mismatch occurs, request is rejected with `409 Conflict`. |
| **ID Enumeration / Guessing** | Malicious user guesses task ID `456` belonging to a project they do not belong to. | Resource-based authorization checks project membership before returning details. Returns `404 Not Found` (or `403 Forbidden`) without disclosing metadata. |
| **Unbounded Query / Memory Spike** | Malicious or buggy client calls `GET /api/v1/tasks` with no pagination parameters. | Enforce bounded pagination: default `pageSize = 20`, maximum `pageSize = 50`. Unbounded queries are blocked. |
| **Message Broker Failure After DB Commit** | Database transaction commits, but network glitch fails to publish to RabbitMQ; notification lost. | Transactional Outbox Pattern: Event is inserted into `NotificationOutbox` in the same SQL transaction. Background worker retries publication until broker acknowledges. |
| **Duplicate Message Consumption** | RabbitMQ redelivers an event during network re-connection; duplicate email sent to user. | Idempotent consumers with a `ProcessedMessages` tracking table. Duplicate event IDs are acknowledged and skipped. |
