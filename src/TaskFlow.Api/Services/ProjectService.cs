using Microsoft.EntityFrameworkCore;
using TaskFlow.Api.Data;
using TaskFlow.Api.DTOs;
using TaskFlow.Api.Models;

namespace TaskFlow.Api.Services;

public class ProjectService : IProjectService
{
    private readonly TaskFlowDbContext _dbContext;
    private readonly ILogger<ProjectService> _logger;

    public ProjectService(TaskFlowDbContext dbContext, ILogger<ProjectService> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task<Result<ProjectResponse>> CreateProjectAsync(CreateProjectRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            return Result<ProjectResponse>.Failure("Project name cannot be empty.");

        if (request.CreatedByUserId == Guid.Empty)
            return Result<ProjectResponse>.Failure("CreatedByUserId must be provided.");

        if (request.StartDateUtc.HasValue && request.EndDateUtc.HasValue && request.StartDateUtc.Value > request.EndDateUtc.Value)
            return Result<ProjectResponse>.Failure("Project start date cannot be later than end date.");

        Project project;
        try
        {
            project = new Project(
                request.Name,
                request.Description,
                request.StartDateUtc,
                request.EndDateUtc,
                request.CreatedByUserId
            );
        }
        catch (ArgumentException ex)
        {
            return Result<ProjectResponse>.Failure(ex.Message);
        }

        _dbContext.Projects.Add(project);
        await _dbContext.SaveChangesAsync(ct);

        _logger.LogInformation("Created new Project {ProjectId} by User {UserId}", project.Id, project.CreatedByUserId);

        return Result<ProjectResponse>.Success(MapToResponse(project));
    }

    public async Task<Result<ProjectResponse>> GetProjectByIdAsync(Guid id, CancellationToken ct = default)
    {
        var project = await _dbContext.Projects
            .Include(p => p.Members)
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == id, ct);

        if (project == null)
            return Result<ProjectResponse>.Failure($"Project with ID '{id}' was not found.");

        return Result<ProjectResponse>.Success(MapToResponse(project));
    }

    public async Task<PagedList<ProjectResponse>> GetProjectsAsync(int page = 1, int pageSize = 10, ProjectStatus? status = null, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 50);

        var query = _dbContext.Projects
            .AsNoTracking()
            .AsQueryable();

        if (status.HasValue)
        {
            query = query.Where(p => p.Status == status.Value);
        }

        var totalCount = await query.CountAsync(ct);

        var projects = await query
            .Include(p => p.Members)
            .OrderByDescending(p => p.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        var items = projects.Select(MapToResponse).ToList();
        return new PagedList<ProjectResponse>(items, totalCount, page, pageSize);
    }

    public async Task<Result<ProjectResponse>> UpdateProjectAsync(Guid id, UpdateProjectRequest request, CancellationToken ct = default)
    {
        var project = await _dbContext.Projects
            .Include(p => p.Members)
            .FirstOrDefaultAsync(p => p.Id == id, ct);

        if (project == null)
            return Result<ProjectResponse>.Failure($"Project with ID '{id}' was not found.");

        var updateResult = project.UpdateDetails(request.Name, request.Description, request.StartDateUtc, request.EndDateUtc);
        if (updateResult.IsFailure)
            return Result<ProjectResponse>.Failure(updateResult.Error!);

        if (request.Status.HasValue)
        {
            project.SetStatus(request.Status.Value);
        }

        await _dbContext.SaveChangesAsync(ct);

        _logger.LogInformation("Updated Project {ProjectId}", project.Id);
        return Result<ProjectResponse>.Success(MapToResponse(project));
    }

    public async Task<Result<ProjectMemberDto>> AddMemberAsync(Guid projectId, AddProjectMemberRequest request, CancellationToken ct = default)
    {
        if (request.UserId == Guid.Empty)
            return Result<ProjectMemberDto>.Failure("UserId cannot be empty.");

        var project = await _dbContext.Projects
            .Include(p => p.Members)
            .FirstOrDefaultAsync(p => p.Id == projectId, ct);

        if (project == null)
            return Result<ProjectMemberDto>.Failure($"Project with ID '{projectId}' was not found.");

        if (project.Members.Any(m => m.UserId == request.UserId))
            return Result<ProjectMemberDto>.Failure("User is already a member of this project.");

        var newMember = new ProjectMember(projectId, request.UserId, request.Role);
        _dbContext.ProjectMembers.Add(newMember);

        try
        {
            await _dbContext.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex)
        {
            _logger.LogWarning(ex, "Failure adding member {UserId} to Project {ProjectId}: {Error}", request.UserId, projectId, ex.InnerException?.Message);
            return Result<ProjectMemberDto>.Failure("User is already a member of this project.");
        }

        _logger.LogInformation("Added User {UserId} with Role {Role} to Project {ProjectId}", request.UserId, request.Role, projectId);

        return Result<ProjectMemberDto>.Success(new ProjectMemberDto(
            newMember.Id,
            newMember.UserId,
            newMember.ProjectRole.ToString(),
            newMember.AddedAtUtc
        ));
    }

    public async Task<Result> RemoveMemberAsync(Guid projectId, Guid userId, CancellationToken ct = default)
    {
        var project = await _dbContext.Projects
            .Include(p => p.Members)
            .FirstOrDefaultAsync(p => p.Id == projectId, ct);

        if (project == null)
            return Result.Failure($"Project with ID '{projectId}' was not found.");

        var member = project.Members.FirstOrDefault(m => m.UserId == userId);
        if (member == null)
            return Result.Failure("User is not a member of this project.");

        if (member.ProjectRole == ProjectRole.Manager && project.Members.Count(m => m.ProjectRole == ProjectRole.Manager) <= 1)
            return Result.Failure("Cannot remove the only project manager from the project.");

        _dbContext.ProjectMembers.Remove(member);
        await _dbContext.SaveChangesAsync(ct);

        _logger.LogInformation("Removed User {UserId} from Project {ProjectId}", userId, projectId);
        return Result.Success();
    }

    private static ProjectResponse MapToResponse(Project project)
    {
        return new ProjectResponse(
            project.Id,
            project.Name,
            project.Description,
            project.StartDateUtc,
            project.EndDateUtc,
            project.Status.ToString(),
            project.CreatedByUserId,
            project.IsArchived,
            project.CreatedAtUtc,
            project.UpdatedAtUtc,
            project.Members.Select(m => new ProjectMemberDto(
                m.Id,
                m.UserId,
                m.ProjectRole.ToString(),
                m.AddedAtUtc
            )).ToList()
        );
    }
}
