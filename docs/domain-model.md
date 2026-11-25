# TaskFlow: Domain Model & Relational Architecture
**Phase 1 — Day 2 Deliverable**  
**Version:** 1.0.0  
**Scope:** Domain Entities, Aggregates, Relational ERD, Indexes, and Hierarchy Constraints.

---

## 1. Domain Entities & Aggregate Boundaries

To maintain clean modular boundaries and data consistency, entities are grouped into cohesive aggregates:

```
┌────────────────────────────────────────────────────────┐
│                   IDENTITY AGGREGATE                   │
│  User ◄─── UserRole ───► Role                          │
└────────────────────────────────────────────────────────┘

┌────────────────────────────────────────────────────────┐
│                   PROJECT AGGREGATE                    │
│  Project (Aggregate Root)                              │
│    └── ProjectMember (Child Entity)                    │
└────────────────────────────────────────────────────────┘

┌────────────────────────────────────────────────────────┐
│                     TASK AGGREGATE                     │
│  TaskItem (Aggregate Root)                             │
│    ├── TaskComment (Child Entity)                      │
│    ├── TaskAttachment (Child Entity)                   │
│    └── TaskActivity (Append-only Audit Log)            │
└────────────────────────────────────────────────────────┘

┌────────────────────────────────────────────────────────┐
│                 NOTIFICATION AGGREGATE                 │
│  NotificationOutbox (Transactional Event Store)        │
└────────────────────────────────────────────────────────┘
```

---

## 2. Relational Entity-Relationship Diagram (ERD)

```mermaid
erDiagram
    User ||--o{ ProjectMember : "belongs to"
    User ||--o{ Project : "created by"
    User ||--o{ TaskItem : "assigned to"
    User ||--o{ TaskItem : "created by"
    User ||--o{ TaskComment : "authored by"
    User ||--o{ TaskAttachment : "uploaded by"
    User ||--o{ TaskActivity : "acted by"

    Project ||--o{ ProjectMember : "has"
    Project ||--o{ TaskItem : "contains"

    TaskItem ||--o{ TaskItem : "parent of"
    TaskItem ||--o{ TaskComment : "contains"
    TaskItem ||--o{ TaskAttachment : "has"
    TaskItem ||--o{ TaskActivity : "audited by"

    User {
        guid Id PK
        string FirstName
        string LastName
        string Email UK
        bool IsActive
        datetimeoffset CreatedAtUtc
    }

    Role {
        guid Id PK
        string Name UK
    }

    Project {
        guid Id PK
        string Name
        string Description
        datetimeoffset StartDateUtc
        datetimeoffset EndDateUtc
        string Status
        guid CreatedByUserId FK
        bool IsArchived
        bool IsDeleted
        datetimeoffset CreatedAtUtc
        datetimeoffset UpdatedAtUtc
    }

    ProjectMember {
        guid Id PK
        guid ProjectId FK
        guid UserId FK
        string ProjectRole
        datetimeoffset AddedAtUtc
    }

    TaskItem {
        guid Id PK
        guid ProjectId FK
        guid ParentTaskId FK "nullable"
        string Title
        string Description
        string Status
        string Priority
        guid AssigneeUserId FK "nullable"
        guid CreatedByUserId FK
        datetimeoffset DueDateUtc "nullable"
        bool IsDeleted
        datetimeoffset CreatedAtUtc
        datetimeoffset UpdatedAtUtc
        bytearray RowVersion
    }

    TaskComment {
        guid Id PK
        guid TaskId FK
        guid AuthorUserId FK
        string Body
        datetimeoffset CreatedAtUtc
        datetimeoffset EditedAtUtc "nullable"
    }

    TaskAttachment {
        guid Id PK
        guid TaskId FK
        guid UploadedByUserId FK
        string OriginalFileName
        string StorageKey UK
        string ContentType
        bigint SizeBytes
        datetimeoffset UploadedAtUtc
    }

    TaskActivity {
        guid Id PK
        guid TaskId FK
        guid ActorUserId FK
        string ActivityType
        string OldValue "nullable"
        string NewValue "nullable"
        datetimeoffset CreatedAtUtc
    }

    NotificationOutbox {
        guid Id PK
        string EventType
        string PayloadJson
        datetimeoffset OccurredAtUtc
        datetimeoffset ProcessedAtUtc "nullable"
        int RetryCount
        string LastError "nullable"
    }
```

---

## 3. Detailed Entity Definitions & Column Specifications

### 3.1. `User` & `Role` (Identity Aggregate)
* **`User` Table:** `Id` (Guid, PK), `FirstName` (nvarchar(100)), `LastName` (nvarchar(100)), `Email` (nvarchar(256), Unique Index), `IsActive` (bit, default 1), `CreatedAtUtc` (datetimeoffset).
* **`Role` Table:** `Id` (Guid, PK), `Name` (nvarchar(50), Unique Index: `Admin`, `ProjectManager`, `Employee`).

### 3.2. `Project` & `ProjectMember` (Project Aggregate)
* **`Project` Table:**
  * `Id` (Guid, PK)
  * `Name` (nvarchar(200), Required)
  * `Description` (nvarchar(max), Nullable)
  * `StartDateUtc` (datetimeoffset, Nullable)
  * `EndDateUtc` (datetimeoffset, Nullable)
  * `Status` (nvarchar(50), default `'Active'`: `Active`, `OnHold`, `Completed`, `Archived`)
  * `CreatedByUserId` (Guid, FK to `User`)
  * `IsArchived` (bit, default 0)
  * `IsDeleted` (bit, default 0)
  * `CreatedAtUtc`, `UpdatedAtUtc` (datetimeoffset)
* **`ProjectMember` Table:**
  * `Id` (Guid, PK)
  * `ProjectId` (Guid, FK to `Project`, DeleteBehavior.Cascade)
  * `UserId` (Guid, FK to `User`, DeleteBehavior.Restrict)
  * `ProjectRole` (nvarchar(50): `Manager`, `Member`)
  * `AddedAtUtc` (datetimeoffset)
  * *Constraint:* Unique composite index on `(ProjectId, UserId)`.

### 3.3. `TaskItem` (Task Aggregate Root)
* **`TaskItem` Table:**
  * `Id` (Guid, PK)
  * `ProjectId` (Guid, FK to `Project`, DeleteBehavior.Restrict)
  * `ParentTaskId` (Guid, FK to `TaskItem`, Nullable, DeleteBehavior.Restrict)
  * `Title` (nvarchar(250), Required)
  * `Description` (nvarchar(max), Nullable)
  * `Status` (nvarchar(50), default `'ToDo'`)
  * `Priority` (nvarchar(50), default `'Medium'`: `Low`, `Medium`, `High`, `Urgent`)
  * `AssigneeUserId` (Guid, FK to `User`, Nullable, DeleteBehavior.SetNull)
  * `CreatedByUserId` (Guid, FK to `User`, DeleteBehavior.Restrict)
  * `DueDateUtc` (datetimeoffset, Nullable)
  * `IsDeleted` (bit, default 0)
  * `CreatedAtUtc`, `UpdatedAtUtc` (datetimeoffset)
  * `RowVersion` (rowversion/timestamp, Concurrency Token)

### 3.4. `TaskComment`, `TaskAttachment` & `TaskActivity`
* **`TaskComment` Table:**
  * `Id` (Guid, PK)
  * `TaskId` (Guid, FK to `TaskItem`, DeleteBehavior.Cascade)
  * `AuthorUserId` (Guid, FK to `User`, DeleteBehavior.Restrict)
  * `Body` (nvarchar(4000), Required)
  * `CreatedAtUtc` (datetimeoffset), `EditedAtUtc` (datetimeoffset, Nullable)
* **`TaskAttachment` Table:**
  * `Id` (Guid, PK)
  * `TaskId` (Guid, FK to `TaskItem`, DeleteBehavior.Cascade)
  * `UploadedByUserId` (Guid, FK to `User`, DeleteBehavior.Restrict)
  * `OriginalFileName` (nvarchar(500), Required)
  * `StorageKey` (nvarchar(100), Required, Unique Index)
  * `ContentType` (nvarchar(100), Required)
  * `SizeBytes` (bigint, Required)
  * `UploadedAtUtc` (datetimeoffset)
* **`TaskActivity` Table (Append-Only Audit Log):**
  * `Id` (Guid, PK)
  * `TaskId` (Guid, FK to `TaskItem`, DeleteBehavior.Cascade)
  * `ActorUserId` (Guid, FK to `User`, DeleteBehavior.Restrict)
  * `ActivityType` (nvarchar(100): `TaskCreated`, `StatusChanged`, `AssigneeChanged`, `DueDateChanged`, `PriorityChanged`, `CommentAdded`, `AttachmentAdded`)
  * `OldValue` (nvarchar(max), Nullable)
  * `NewValue` (nvarchar(max), Nullable)
  * `CreatedAtUtc` (datetimeoffset)

### 3.5. `NotificationOutbox` (Transactional Event Store)
* `Id` (Guid, PK)
* `EventType` (nvarchar(200), Required)
* `PayloadJson` (nvarchar(max), Required)
* `OccurredAtUtc` (datetimeoffset, Required)
* `ProcessedAtUtc` (datetimeoffset, Nullable)
* `RetryCount` (int, default 0)
* `LastError` (nvarchar(max), Nullable)

---

## 4. Indexing Strategy & Query Optimization

| Table | Index Name | Columns | Purpose / Query Target |
| :--- | :--- | :--- | :--- |
| `User` | `IX_User_Email` | `(Email)` UNIQUE | Fast login and email uniqueness lookup. |
| `ProjectMember` | `IX_ProjectMember_Project_User` | `(ProjectId, UserId)` UNIQUE | Prevent duplicate membership, fast membership check. |
| `ProjectMember` | `IX_ProjectMember_User_Project` | `(UserId, ProjectId)` | Fast listing of projects a specific user belongs to. |
| `TaskItem` | `IX_TaskItem_Project_Status` | `(ProjectId, Status)` | Project task board and filtered task listings. |
| `TaskItem` | `IX_TaskItem_Assignee_Status` | `(AssigneeUserId, Status)` INCLUDE `(DueDateUtc, Priority)` | **My Tasks** dashboard query optimization. |
| `TaskItem` | `IX_TaskItem_ParentTaskId` | `(ParentTaskId)` WHERE `ParentTaskId IS NOT NULL` | Fast retrieval of child subtasks. |
| `TaskItem` | `IX_TaskItem_DueDate` | `(DueDateUtc)` WHERE `DueDateUtc IS NOT NULL` | Overdue task monitoring and calendar queries. |
| `TaskActivity` | `IX_TaskActivity_Task_CreatedAt` | `(TaskId, CreatedAtUtc DESC)` | Reverse-chronological activity timeline query. |
| `NotificationOutbox` | `IX_Outbox_Unprocessed` | `(ProcessedAtUtc, OccurredAtUtc)` WHERE `ProcessedAtUtc IS NULL` | Fast polling of pending outbox events for background worker. |

---

## 5. Subtask Hierarchy Rules & Cycle Detection

### 5.1. Structural Rules
1. **Bounded Depth:** The system enforces a maximum hierarchy depth of **2** (Root Parent Task $\rightarrow$ Subtask). A subtask cannot have its own subtasks.
2. **Same Project Enclosure:**
   $$\text{ParentTask.ProjectId} == \text{Subtask.ProjectId}$$
   A task cannot belong to Project A while its parent belongs to Project B.

### 5.2. Cycle Prevention Algorithm (Pseudo-Code)
```csharp
public async Task<Result> ValidateHierarchyAsync(Guid taskId, Guid? proposedParentId, Guid projectId, CancellationToken ct)
{
    if (!proposedParentId.HasValue)
        return Result.Success();

    // Rule 1: Cannot parent to itself
    if (taskId == proposedParentId.Value)
        return Result.Failure("A task cannot be its own parent.");

    // Rule 2: Proposed parent must exist and belong to the same project
    var parent = await _dbContext.Tasks
        .AsNoTracking()
        .Select(t => new { t.Id, t.ProjectId, t.ParentTaskId })
        .FirstOrDefaultAsync(t => t.Id == proposedParentId.Value, ct);

    if (parent == null)
        return Result.Failure("Proposed parent task does not exist.");

    if (parent.ProjectId != projectId)
        return Result.Failure("Parent task must belong to the same project.");

    // Rule 3: Depth check - The parent cannot already be a child of another task
    if (parent.ParentTaskId.HasValue)
        return Result.Failure("Subtasks cannot have nested child tasks (Maximum depth is 2).");

    // Rule 4: Cycle check - If updating an existing task, ensure proposed parent is not already a descendant of this task
    var hasChildMatchingParent = await _dbContext.Tasks
        .AnyAsync(t => t.ParentTaskId == taskId && t.Id == proposedParentId.Value, ct);

    if (hasChildMatchingParent)
        return Result.Failure("Circular task hierarchy detected: Cannot set child as parent.");

    return Result.Success();
}
```
