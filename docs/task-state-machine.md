# TaskFlow: Task State Machine & Workflow Specification
**Phase 1 — Day 2 Deliverable**  
**Version:** 1.0.0  
**Scope:** State Transition Diagram, Role Transition Matrix, Invariant Enforcement, and Domain Code Design.

---

## 1. Task State Machine Diagram

```mermaid
stateDiagram-v2
    [*] --> ToDo : Task Created

    ToDo --> InProgress : Start Work [Assignee, PM, Admin]
    ToDo --> Blocked : Flag Impediment [Assignee, PM, Admin]

    InProgress --> InReview : Submit for Review [Assignee, PM, Admin]
    InProgress --> Blocked : Flag Impediment [Assignee, PM, Admin]
    InProgress --> ToDo : Return to Backlog [Assignee, PM, Admin]

    Blocked --> ToDo : Unblock to Backlog [Assignee, PM, Admin]
    Blocked --> InProgress : Unblock to Active [Assignee, PM, Admin]
    Blocked --> InReview : Unblock to Review [Assignee, PM, Admin]

    InReview --> Done : Accept & Complete [PM, Admin ONLY]
    InReview --> InProgress : Request Changes [PM, Admin ONLY]

    Done --> InProgress : Reopen Task [PM, Admin ONLY]
    Done --> [*]
```

---

## 2. Formal State Definitions

1. **`ToDo` (Backlog / Not Started):**
   - The initial state for all newly created tasks.
   - Task has been specified and prioritised.
   - May or may not have an assigned employee yet.
2. **`InProgress` (Active Execution):**
   - Work is actively underway by the designated assignee.
   - Pre-condition: Task **must** have an assigned employee before entering `InProgress`.
3. **`InReview` (Verification / Quality Gate):**
   - The assignee has completed implementation and submitted the work for verification (code review, QA, or PM review).
   - The task is locked from regular editing while in review.
4. **`Done` (Accepted & Completed):**
   - Terminal active state. Work has been formally accepted by a Project Manager or Admin.
   - **Crucial Rule:** Employees cannot mark their own work as `Done`. Only project leadership can transition `InReview` $\rightarrow$ `Done`.
5. **`Blocked` (Paused / External Impediment):**
   - Can be entered from any active state (`ToDo`, `InProgress`, `InReview`) when an external blocker (dependency, access, defect) prevents continuation.
   - When unblocking, the system restores the task to an appropriate active state, preserving audit context.

---

## 3. Transition Matrix & Role Access

| Transition ID | Source State | Target State | Permitted Roles | Pre-Conditions & Domain Invariants |
| :---: | :---: | :---: | :---: | :--- |
| **T-01** | `None` | `ToDo` | PM, Admin | Valid Title, valid ProjectId. |
| **T-02** | `ToDo` | `InProgress` | Assignee, PM, Admin | `AssigneeUserId != null` (must have an assignee). |
| **T-03** | `ToDo` | `Blocked` | Assignee, PM, Admin | Comment explaining blocker is recommended. |
| **T-04** | `InProgress` | `InReview` | Assignee, PM, Admin | Work completed by assignee. |
| **T-05** | `InProgress` | `Blocked` | Assignee, PM, Admin | Blocker encountered during active work. |
| **T-06** | `InProgress` | `ToDo` | Assignee, PM, Admin | Deprioritized or returned to backlog. |
| **T-07** | `InReview` | `Done` | **PM, Admin ONLY** | **Strict Boundary:** Employee cannot accept own work. |
| **T-08** | `InReview` | `InProgress` | **PM, Admin ONLY** | Review rejected; feedback provided for revision. |
| **T-09** | `Blocked` | `ToDo` | Assignee, PM, Admin | Blocker cleared; placed back in backlog. |
| **T-10** | `Blocked` | `InProgress` | Assignee, PM, Admin | Blocker cleared; resuming work immediately. |
| **T-11** | `Blocked` | `InReview` | Assignee, PM, Admin | Blocker cleared; resuming review stage. |
| **T-12** | `Done` | `InProgress` | **PM, Admin ONLY** | Re-opened task due to newly found defect. |

### Prohibited / Invalid Transitions (Must return HTTP `400 Bad Request`):
* `ToDo` $\rightarrow$ `Done` (Bypasses active work and review stages).
* `ToDo` $\rightarrow$ `InReview` (Cannot submit work that was never started).
* `InReview` $\rightarrow$ `ToDo` (Must be rejected back to `InProgress` first).
* `Done` $\rightarrow$ `ToDo` / `InReview` / `Blocked` (Must reopen to `InProgress` first).
* Any status update attempted by an employee who is **not** the assigned user (Must return HTTP `403 Forbidden`).

---

## 4. Domain Entity Method Implementation (Rich Domain Model)

Rather than manipulating strings in a controller, the transition logic lives inside the `TaskItem` entity:

```csharp
public class TaskItem
{
    public Guid Id { get; private set; }
    public Guid ProjectId { get; private set; }
    public TaskStatus Status { get; private set; }
    public Guid? AssigneeUserId { get; private set; }
    public byte[] RowVersion { get; private set; } = [];
    public DateTimeOffset UpdatedAtUtc { get; private set; }

    // Domain State Transition Method
    public Result TransitionStatus(TaskStatus newStatus, User actor, string? reason = null)
    {
        if (Status == newStatus)
            return Result.Success(); // Idempotent no-op

        // 1. Role & Permission Guards
        bool isPMOrAdmin = actor.Role == SystemRole.Admin || actor.Role == SystemRole.ProjectManager;
        bool isAssignee = AssigneeUserId.HasValue && AssigneeUserId.Value == actor.Id;

        if (!isPMOrAdmin && !isAssignee)
        {
            return Result.Failure("Forbidden: You are not authorized to update the status of this task.");
        }

        // 2. Acceptance Guard: Only PM or Admin can mark Done or Reopen Done tasks
        if (newStatus == TaskStatus.Done && !isPMOrAdmin)
        {
            return Result.Failure("Forbidden: Only a Project Manager or Admin can accept a task as Done.");
        }

        if (Status == TaskStatus.Done && !isPMOrAdmin)
        {
            return Result.Failure("Forbidden: Only a Project Manager or Admin can reopen a completed task.");
        }

        // 3. Invariant: Must have an assignee to enter InProgress
        if (newStatus == TaskStatus.InProgress && !AssigneeUserId.HasValue)
        {
            return Result.Failure("Validation: A task must have an assigned member before work can begin.");
        }

        // 4. Valid Transition State Machine Check
        if (!IsValidTransition(Status, newStatus))
        {
            return Result.Failure($"Invalid Transition: Cannot transition task from '{Status}' to '{newStatus}'.");
        }

        // 5. Apply state change & record domain event
        var oldStatus = Status;
        Status = newStatus;
        UpdatedAtUtc = DateTimeOffset.UtcNow;

        // Register domain event for Outbox publication
        AddDomainEvent(new TaskStatusChangedDomainEvent(Id, ProjectId, oldStatus, newStatus, actor.Id, reason));

        return Result.Success();
    }

    private static bool IsValidTransition(TaskStatus current, TaskStatus target)
    {
        return (current, target) switch
        {
            (TaskStatus.ToDo, TaskStatus.InProgress) => true,
            (TaskStatus.ToDo, TaskStatus.Blocked)    => true,

            (TaskStatus.InProgress, TaskStatus.InReview) => true,
            (TaskStatus.InProgress, TaskStatus.Blocked)  => true,
            (TaskStatus.InProgress, TaskStatus.ToDo)     => true,

            (TaskStatus.InReview, TaskStatus.Done)       => true,
            (TaskStatus.InReview, TaskStatus.InProgress) => true,

            (TaskStatus.Blocked, TaskStatus.ToDo)       => true,
            (TaskStatus.Blocked, TaskStatus.InProgress) => true,
            (TaskStatus.Blocked, TaskStatus.InReview)   => true,

            (TaskStatus.Done, TaskStatus.InProgress)     => true,

            _ => false
        };
    }
}
```

---

## 5. Concurrency Conflict Handling

When two users or processes attempt to transition a task's status concurrently:
1. Client 1 sends `PATCH /api/v1/tasks/{id}/status` with `RowVersion: "AAAAAA=="`.
2. Client 2 sends `PATCH /api/v1/tasks/{id}/status` with `RowVersion: "AAAAAA=="`.
3. Client 1's transaction commits first. SQL Server updates `Status` and automatically regenerates `RowVersion` to `"BBBBBB=="`.
4. Client 2's transaction attempts to commit with `WHERE Id = @id AND RowVersion = @rowVersion ("AAAAAA==")`.
5. 0 rows are affected. EF Core throws `DbUpdateConcurrencyException`.
6. API exception middleware catches the exception and returns:
   ```json
   {
     "type": "https://httpstatuses.com/409",
     "title": "Conflict",
     "status": 409,
     "detail": "The task was modified by another user while you were editing. Please refresh to inspect the latest state before attempting your change.",
     "instance": "/api/v1/tasks/d8b3.../status",
     "traceId": "00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01"
   }
   ```
