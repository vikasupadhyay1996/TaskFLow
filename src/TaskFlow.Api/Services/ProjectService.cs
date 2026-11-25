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
        // 1. Input Validation
        if (string.IsNullOrWhiteSpace(request.Name))
            return Result<ProjectResponse>.Failure("Project name cannot be empty.");

        if (request.CreatedByUserId == Guid.Empty)
            return Result<ProjectResponse>.Failure("CreatedByUserId must be provided.");

        if (request.StartDateUtc.HasValue && request.EndDateUtc.HasValue && request.StartDateUtc.Value > request.EndDateUtc.Value)
            return Result<ProjectResponse>.Failure("Project start date cannot be later than end date.");

        // 2. Domain Entity Construction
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

        // 3. Persistence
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

    public async Task<List<ProjectResponse>> GetProjectsAsync(CancellationToken ct = default)
    {
        var projects = await _dbContext.Projects
            .Include(p => p.Members)
            .AsNoTracking()
            .OrderByDescending(p => p.CreatedAtUtc)
            .ToListAsync(ct);

        return projects.Select(MapToResponse).ToList();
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
