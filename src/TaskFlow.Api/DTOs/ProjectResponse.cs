namespace TaskFlow.Api.DTOs;

public record ProjectResponse(
    Guid Id,
    string Name,
    string? Description,
    DateTimeOffset? StartDateUtc,
    DateTimeOffset? EndDateUtc,
    string Status,
    Guid CreatedByUserId,
    bool IsArchived,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    List<ProjectMemberDto> Members
);
