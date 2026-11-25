using TaskFlow.Api.DTOs;
using TaskFlow.Api.Models;

namespace TaskFlow.Api.Services;

public interface IProjectService
{
    Task<Result<ProjectResponse>> CreateProjectAsync(CreateProjectRequest request, CancellationToken ct = default);
    Task<Result<ProjectResponse>> GetProjectByIdAsync(Guid id, CancellationToken ct = default);
    Task<List<ProjectResponse>> GetProjectsAsync(CancellationToken ct = default);
}
