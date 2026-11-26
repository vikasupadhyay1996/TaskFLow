using TaskFlow.Api.DTOs;
using TaskFlow.Api.Models;

namespace TaskFlow.Api.Services;

public interface IProjectService
{
    Task<Result<ProjectResponse>> CreateProjectAsync(CreateProjectRequest request, CancellationToken ct = default);
    Task<Result<ProjectResponse>> GetProjectByIdAsync(Guid id, CancellationToken ct = default);
    Task<PagedList<ProjectResponse>> GetProjectsAsync(int page = 1, int pageSize = 10, ProjectStatus? status = null, CancellationToken ct = default);
    Task<Result<ProjectResponse>> UpdateProjectAsync(Guid id, UpdateProjectRequest request, CancellationToken ct = default);
    Task<Result<ProjectMemberDto>> AddMemberAsync(Guid projectId, AddProjectMemberRequest request, CancellationToken ct = default);
    Task<Result> RemoveMemberAsync(Guid projectId, Guid userId, CancellationToken ct = default);
}
