using TaskFlow.Api.Models;

namespace TaskFlow.Api.DTOs;

public record AddProjectMemberRequest(
    Guid UserId,
    ProjectRole Role
);
