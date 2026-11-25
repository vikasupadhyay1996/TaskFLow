# TaskFlow: API Contract Specifications & DTO Schemas
**Phase 1 — Day 3 Deliverable**  
**Version:** 1.0.0  
**Format:** RESTful JSON • RFC 7807 ProblemDetails • ISO 8601 UTC

---

## 1. Global API Standards

- **Base URI:** `/api/v1`
- **Date/Time Standard:** UTC formatted as ISO 8601 (e.g. `2026-11-24T05:30:00Z`).
- **Pagination Conventions:**
  - `page`: 1-based index (default `1`).
  - `pageSize`: Number of items per page (default `20`, maximum `50`).
  - Response wrapper: `PagedList<T>` containing `items`, `page`, `pageSize`, `totalCount`, `totalPages`, `hasPreviousPage`, `hasNextPage`.
- **Concurrency Token:** Concurrency token passed as Base64 string `rowVersion` in update requests.
- **Error Response Standard:** RFC 7807 `ProblemDetails` with `traceId`.

---

## 2. Core Endpoint Specifications

### 2.1. Projects Endpoints

#### `POST /api/v1/projects`
* **Purpose:** Create a new project.
* **Access:** Admin, ProjectManager.
* **Request Body (`CreateProjectRequest`):**
  ```json
  {
    "name": "Q1 Infrastructure Modernization",
    "description": "Migration of core microservices to .NET 10",
    "startDateUtc": "2026-01-01T00:00:00Z",
    "endDateUtc": "2026-03-31T23:59:59Z"
  }
  ```
* **Success Response (`201 Created`):**
  * Header: `Location: /api/v1/projects/5f4e3d2c-1b0a-4a5b-9c8d-7e6f5a4b3c2d`
  * Body: `ProjectResponse`

#### `GET /api/v1/projects/{projectId}`
* **Purpose:** Retrieve project details and member roster.
* **Access:** Project Members, PM, Admin.
* **Success Response (`200 OK`):**
  ```json
  {
    "id": "5f4e3d2c-1b0a-4a5b-9c8d-7e6f5a4b3c2d",
    "name": "Q1 Infrastructure Modernization",
    "description": "Migration of core microservices to .NET 10",
    "startDateUtc": "2026-01-01T00:00:00Z",
    "endDateUtc": "2026-03-31T23:59:59Z",
    "status": "Active",
    "createdByUserId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
    "members": [
      {
        "userId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
        "name": "Alice Smith",
        "email": "alice@taskflow.local",
        "projectRole": "Manager"
      },
      {
        "userId": "7ba85f64-5717-4562-b3fc-2c963f66afa9",
        "name": "Bob Jones",
        "email": "bob@taskflow.local",
        "projectRole": "Member"
      }
    ],
    "createdAtUtc": "2026-01-01T08:00:00Z"
  }
  ```

#### `POST /api/v1/projects/{projectId}/members`
* **Purpose:** Add an active employee to the project roster.
* **Access:** PM assigned to project, Admin.
* **Request Body:**
  ```json
  {
    "userId": "7ba85f64-5717-4562-b3fc-2c963f66afa9",
    "projectRole": "Member"
  }
  ```
* **Success Response:** `200 OK` (or `201 Created`).

---

### 2.2. Tasks Endpoints

#### `POST /api/v1/projects/{projectId}/tasks`
* **Purpose:** Create a root parent task within a project.
* **Access:** PM assigned to project, Admin.
* **Request Body (`CreateTaskRequest`):**
  ```json
  {
    "title": "Provision Cloud Infrastructure",
    "description": "Configure Terraform scripts for SQL Server and RabbitMQ",
    "priority": "High",
    "dueDateUtc": "2026-02-15T18:00:00Z",
    "assigneeUserId": "7ba85f64-5717-4562-b3fc-2c963f66afa9"
  }
  ```
* **Success Response (`201 Created`):** `TaskResponse`.

#### `POST /api/v1/tasks/{taskId}/subtasks`
* **Purpose:** Create a subtask beneath an existing parent task.
* **Access:** PM assigned to project, Admin.
* **Request Body:**
  ```json
  {
    "title": "Write Terraform modules for VPC",
    "description": "Subnets, security groups, and routing tables",
    "priority": "Medium",
    "dueDateUtc": "2026-02-10T18:00:00Z",
    "assigneeUserId": "7ba85f64-5717-4562-b3fc-2c963f66afa9"
  }
  ```
* **Success Response (`201 Created`):** `TaskResponse`.

#### `GET /api/v1/tasks/{taskId}`
* **Purpose:** Retrieve task detail, including parent summary, child subtasks, and project context.
* **Access:** Project Members, PM, Admin.
* **Success Response (`200 OK`):**
  ```json
  {
    "id": "11111111-2222-3333-4444-555555555555",
    "projectId": "5f4e3d2c-1b0a-4a5b-9c8d-7e6f5a4b3c2d",
    "projectName": "Q1 Infrastructure Modernization",
    "parentTask": {
      "id": "00000000-2222-3333-4444-555555555555",
      "title": "Provision Cloud Infrastructure"
    },
    "title": "Write Terraform modules for VPC",
    "description": "Subnets, security groups, and routing tables",
    "status": "InProgress",
    "priority": "Medium",
    "assignee": {
      "userId": "7ba85f64-5717-4562-b3fc-2c963f66afa9",
      "name": "Bob Jones",
      "email": "bob@taskflow.local"
    },
    "dueDateUtc": "2026-02-10T18:00:00Z",
    "subtasks": [],
    "rowVersion": "AAAAAAAAB9Q=",
    "createdAtUtc": "2026-01-05T10:00:00Z",
    "updatedAtUtc": "2026-01-06T14:30:00Z"
  }
  ```

#### `PATCH /api/v1/tasks/{taskId}/status`
* **Purpose:** Advance task through allowed state machine transitions.
* **Access:** Assigned Employee, PM, Admin.
* **Request Body (`UpdateTaskStatusRequest`):**
  ```json
  {
    "status": "InReview",
    "rowVersion": "AAAAAAAAB9Q=",
    "comment": "Completed Terraform modules, verified dry run in sandbox."
  }
  ```
* **Success Response (`200 OK`):**
  ```json
  {
    "taskId": "11111111-2222-3333-4444-555555555555",
    "previousStatus": "InProgress",
    "newStatus": "InReview",
    "newRowVersion": "AAAAAAAAB9U=",
    "updatedAtUtc": "2026-01-07T09:15:00Z"
  }
  ```
* **Failure Responses:**
  - `400 Bad Request`: Invalid transition (e.g., `ToDo` to `Done`).
  - `403 Forbidden`: Caller is not assigned to this task and not PM/Admin.
  - `409 Conflict`: Stale `rowVersion` (task modified concurrently).

#### `POST /api/v1/tasks/{taskId}/assign`
* **Purpose:** Assign or reassign a task to an active project member.
* **Access:** PM assigned to project, Admin.
* **Request Body:**
  ```json
  {
    "assigneeUserId": "7ba85f64-5717-4562-b3fc-2c963f66afa9"
  }
  ```
* **Success Response:** `200 OK`.

#### `GET /api/v1/tasks/my`
* **Purpose:** Retrieve assigned tasks for current logged-in employee.
* **Access:** Authenticated User.
* **Query Parameters:** `page=1&pageSize=20&status=InProgress&sortBy=dueDateUtc&sortDirection=asc`
* **Success Response (`200 OK`):** `PagedList<TaskSummaryResponse>`.

---

### 2.3. Comments & Attachments Endpoints

#### `POST /api/v1/tasks/{taskId}/comments`
* **Request Body:**
  ```json
  {
    "body": "Blocked by cloud firewall approval ticket SEC-104."
  }
  ```
* **Success Response (`201 Created`):** `TaskCommentResponse`.

#### `POST /api/v1/tasks/{taskId}/attachments`
* **Format:** `multipart/form-data` with form field `file`.
* **Success Response (`201 Created`):**
  ```json
  {
    "attachmentId": "88888888-4444-4444-4444-888888888888",
    "originalFileName": "architecture_v2.pdf",
    "contentType": "application/pdf",
    "sizeBytes": 2457600,
    "uploadedAtUtc": "2026-01-07T11:00:00Z"
  }
  ```

#### `GET /api/v1/attachments/{attachmentId}/download`
* **Purpose:** Stream authorized attachment binary bytes.
* **Headers:** `Content-Disposition: attachment; filename="architecture_v2.pdf"`.
* **Access:** Verified project member only.

---

## 3. Standardized ProblemDetails Error Contract (RFC 7807)

All non-2xx responses return this standard structure:

```json
{
  "type": "https://httpstatuses.com/409",
  "title": "Conflict",
  "status": 409,
  "detail": "The task was modified by another user concurrently. Please reload the latest task state and retry.",
  "instance": "/api/v1/tasks/11111111-2222-3333-4444-555555555555/status",
  "traceId": "00-880ab96b6d8cf96987f2ff8e7b165249-f0270a312019b884-01"
}
```
