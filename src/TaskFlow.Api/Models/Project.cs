namespace TaskFlow.Api.Models;

public class Project
{
    private readonly List<ProjectMember> _members = [];

    public Guid Id { get; private set; } = Guid.NewGuid();
    public string Name { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public DateTimeOffset? StartDateUtc { get; private set; }
    public DateTimeOffset? EndDateUtc { get; private set; }
    public ProjectStatus Status { get; private set; } = ProjectStatus.Active;
    public Guid CreatedByUserId { get; private set; }
    public bool IsArchived { get; private set; }
    public bool IsDeleted { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public IReadOnlyCollection<ProjectMember> Members => _members.AsReadOnly();

    // EF Core constructor
    private Project() { }

    public Project(
        string name,
        string? description,
        DateTimeOffset? startDateUtc,
        DateTimeOffset? endDateUtc,
        Guid createdByUserId)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Project name cannot be empty.", nameof(name));
        if (createdByUserId == Guid.Empty)
            throw new ArgumentException("CreatedByUserId cannot be empty.", nameof(createdByUserId));

        ValidateDateRange(startDateUtc, endDateUtc);

        Name = name.Trim();
        Description = description?.Trim();
        StartDateUtc = startDateUtc;
        EndDateUtc = endDateUtc;
        CreatedByUserId = createdByUserId;
        Status = ProjectStatus.Active;
        IsArchived = false;
        IsDeleted = false;
        CreatedAtUtc = DateTimeOffset.UtcNow;
        UpdatedAtUtc = DateTimeOffset.UtcNow;

        // Auto-assign creator as Project Manager
        _members.Add(new ProjectMember(Id, createdByUserId, ProjectRole.Manager));
    }

    public Result UpdateDetails(string name, string? description, DateTimeOffset? startDateUtc, DateTimeOffset? endDateUtc)
    {
        if (string.IsNullOrWhiteSpace(name))
            return Result.Failure("Project name cannot be empty.");

        try
        {
            ValidateDateRange(startDateUtc, endDateUtc);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(ex.Message);
        }

        Name = name.Trim();
        Description = description?.Trim();
        StartDateUtc = startDateUtc;
        EndDateUtc = endDateUtc;
        UpdatedAtUtc = DateTimeOffset.UtcNow;

        return Result.Success();
    }

    public Result AddMember(Guid userId, ProjectRole role)
    {
        if (userId == Guid.Empty)
            return Result.Failure("UserId cannot be empty.");

        if (_members.Any(m => m.UserId == userId))
            return Result.Failure("User is already a member of this project.");

        _members.Add(new ProjectMember(Id, userId, role));
        UpdatedAtUtc = DateTimeOffset.UtcNow;
        return Result.Success();
    }

    public Result RemoveMember(Guid userId)
    {
        var member = _members.FirstOrDefault(m => m.UserId == userId);
        if (member == null)
            return Result.Failure("User is not a member of this project.");

        if (member.ProjectRole == ProjectRole.Manager && _members.Count(m => m.ProjectRole == ProjectRole.Manager) <= 1)
            return Result.Failure("Cannot remove the only project manager from the project.");

        _members.Remove(member);
        UpdatedAtUtc = DateTimeOffset.UtcNow;
        return Result.Success();
    }

    public void SetStatus(ProjectStatus status)
    {
        Status = status;
        IsArchived = status == ProjectStatus.Archived;
        UpdatedAtUtc = DateTimeOffset.UtcNow;
    }

    public void Archive()
    {
        SetStatus(ProjectStatus.Archived);
    }

    private static void ValidateDateRange(DateTimeOffset? startDate, DateTimeOffset? endDate)
    {
        if (startDate.HasValue && endDate.HasValue && startDate.Value > endDate.Value)
        {
            throw new ArgumentException("Project start date cannot be later than end date.");
        }
    }
}
