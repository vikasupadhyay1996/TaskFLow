namespace TaskFlow.Api.Models;

public class ProjectMember
{
    public Guid Id { get; private set; }
    public Guid ProjectId { get; private set; }
    public Guid UserId { get; private set; }
    public ProjectRole ProjectRole { get; private set; }
    public DateTimeOffset AddedAtUtc { get; private set; }

    // EF Core constructor
    private ProjectMember() { }

    public ProjectMember(Guid projectId, Guid userId, ProjectRole projectRole)
    {
        if (projectId == Guid.Empty) throw new ArgumentException("ProjectId cannot be empty.", nameof(projectId));
        if (userId == Guid.Empty) throw new ArgumentException("UserId cannot be empty.", nameof(userId));

        Id = Guid.NewGuid();
        ProjectId = projectId;
        UserId = userId;
        ProjectRole = projectRole;
        AddedAtUtc = DateTimeOffset.UtcNow;
    }
}
