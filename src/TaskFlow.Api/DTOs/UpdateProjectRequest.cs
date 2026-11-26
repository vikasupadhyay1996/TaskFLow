using TaskFlow.Api.Models;

namespace TaskFlow.Api.DTOs;

public record UpdateProjectRequest(
    string Name,
    string? Description,
    DateTimeOffset? StartDateUtc,
    DateTimeOffset? EndDateUtc,
    ProjectStatus? Status
);
