namespace TaskFlow.Api.DTOs;

public record CreateProjectRequest(
    string Name,
    string? Description,
    DateTimeOffset? StartDateUtc,
    DateTimeOffset? EndDateUtc,
    Guid CreatedByUserId
);
