using Microsoft.EntityFrameworkCore;
using TaskFlow.Api.Models;

namespace TaskFlow.Api.Data.Seed;

public static class DbSeeder
{
    public static async Task SeedAsync(TaskFlowDbContext context)
    {
        if (await context.Projects.AnyAsync())
            return;

        var devAdminUserId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var devEmployeeUserId = Guid.Parse("22222222-2222-2222-2222-222222222222");

        var demoProject = new Project(
            name: "TaskFlow Core Platform",
            description: "Task and Project Management System implementation.",
            startDateUtc: DateTimeOffset.UtcNow,
            endDateUtc: DateTimeOffset.UtcNow.AddMonths(3),
            createdByUserId: devAdminUserId
        );

        demoProject.AddMember(devEmployeeUserId, ProjectRole.Member);

        context.Projects.Add(demoProject);
        await context.SaveChangesAsync();
    }
}
