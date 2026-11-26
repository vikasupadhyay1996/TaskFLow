using FluentAssertions;
using TaskFlow.Api.Models;
using Xunit;

namespace TaskFlow.UnitTests.Models;

public class ProjectTests
{
    private readonly Guid _creatorId = Guid.NewGuid();

    [Fact]
    public void Constructor_WhenValidInputs_ShouldInitializeProjectAndAutoAssignManager()
    {
        // Arrange
        var name = "TaskFlow Core";
        var description = "Architecture foundation";
        var startDate = DateTimeOffset.UtcNow;
        var endDate = startDate.AddMonths(2);

        // Act
        var project = new Project(name, description, startDate, endDate, _creatorId);

        // Assert
        project.Id.Should().NotBeEmpty();
        project.Name.Should().Be(name);
        project.Description.Should().Be(description);
        project.StartDateUtc.Should().Be(startDate);
        project.EndDateUtc.Should().Be(endDate);
        project.Status.Should().Be(ProjectStatus.Active);
        project.CreatedByUserId.Should().Be(_creatorId);
        project.IsArchived.Should().BeFalse();
        project.IsDeleted.Should().BeFalse();
        project.Members.Should().HaveCount(1);

        var manager = project.Members.First();
        manager.UserId.Should().Be(_creatorId);
        manager.ProjectRole.Should().Be(ProjectRole.Manager);
        manager.ProjectId.Should().Be(project.Id);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_WhenNameIsEmptyOrWhitespace_ShouldThrowArgumentException(string invalidName)
    {
        // Act
        Action act = () => new Project(invalidName, "Desc", null, null, _creatorId);

        // Assert
        act.Should().Throw<ArgumentException>()
            .WithMessage("*Project name cannot be empty.*");
    }

    [Fact]
    public void Constructor_WhenCreatedByUserIdIsEmpty_ShouldThrowArgumentException()
    {
        // Act
        Action act = () => new Project("Project Alpha", "Desc", null, null, Guid.Empty);

        // Assert
        act.Should().Throw<ArgumentException>()
            .WithMessage("*CreatedByUserId cannot be empty.*");
    }

    [Fact]
    public void Constructor_WhenStartDateIsAfterEndDate_ShouldThrowArgumentException()
    {
        // Arrange
        var startDate = DateTimeOffset.UtcNow.AddDays(10);
        var endDate = DateTimeOffset.UtcNow; // earlier than start

        // Act
        Action act = () => new Project("Project Alpha", "Desc", startDate, endDate, _creatorId);

        // Assert
        act.Should().Throw<ArgumentException>()
            .WithMessage("*Project start date cannot be later than end date.*");
    }

    [Fact]
    public void UpdateDetails_WhenValidInputs_ShouldUpdatePropertiesAndReturnSuccess()
    {
        // Arrange
        var project = new Project("Original Name", "Original Desc", null, null, _creatorId);
        var newStart = DateTimeOffset.UtcNow;
        var newEnd = newStart.AddDays(30);

        // Act
        var result = project.UpdateDetails("Updated Name", "Updated Desc", newStart, newEnd);

        // Assert
        result.IsSuccess.Should().BeTrue();
        project.Name.Should().Be("Updated Name");
        project.Description.Should().Be("Updated Desc");
        project.StartDateUtc.Should().Be(newStart);
        project.EndDateUtc.Should().Be(newEnd);
    }

    [Fact]
    public void UpdateDetails_WhenStartDateIsAfterEndDate_ShouldReturnFailure()
    {
        // Arrange
        var project = new Project("Original Name", "Original Desc", null, null, _creatorId);
        var newStart = DateTimeOffset.UtcNow.AddDays(20);
        var newEnd = DateTimeOffset.UtcNow.AddDays(5);

        // Act
        var result = project.UpdateDetails("Updated Name", "Updated Desc", newStart, newEnd);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("Project start date cannot be later than end date");
    }

    [Fact]
    public void AddMember_WhenValidMember_ShouldAddMemberAndReturnSuccess()
    {
        // Arrange
        var project = new Project("Alpha", "Desc", null, null, _creatorId);
        var newUserId = Guid.NewGuid();

        // Act
        var result = project.AddMember(newUserId, ProjectRole.Member);

        // Assert
        result.IsSuccess.Should().BeTrue();
        project.Members.Should().HaveCount(2);
        project.Members.Should().Contain(m => m.UserId == newUserId && m.ProjectRole == ProjectRole.Member);
    }

    [Fact]
    public void AddMember_WhenUserIsAlreadyMember_ShouldReturnFailure()
    {
        // Arrange
        var project = new Project("Alpha", "Desc", null, null, _creatorId);

        // Act (Creator is already a member)
        var result = project.AddMember(_creatorId, ProjectRole.Member);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("User is already a member of this project.");
        project.Members.Should().HaveCount(1);
    }

    [Fact]
    public void AddMember_WhenUserIdIsEmpty_ShouldReturnFailure()
    {
        // Arrange
        var project = new Project("Alpha", "Desc", null, null, _creatorId);

        // Act
        var result = project.AddMember(Guid.Empty, ProjectRole.Member);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("UserId cannot be empty.");
    }

    [Fact]
    public void RemoveMember_WhenRegularMemberExists_ShouldRemoveAndReturnSuccess()
    {
        // Arrange
        var project = new Project("Alpha", "Desc", null, null, _creatorId);
        var employeeUserId = Guid.NewGuid();
        project.AddMember(employeeUserId, ProjectRole.Member);

        // Act
        var result = project.RemoveMember(employeeUserId);

        // Assert
        result.IsSuccess.Should().BeTrue();
        project.Members.Should().HaveCount(1);
        project.Members.Should().NotContain(m => m.UserId == employeeUserId);
    }

    [Fact]
    public void RemoveMember_WhenUserIsNotMember_ShouldReturnFailure()
    {
        // Arrange
        var project = new Project("Alpha", "Desc", null, null, _creatorId);
        var nonMemberId = Guid.NewGuid();

        // Act
        var result = project.RemoveMember(nonMemberId);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("User is not a member of this project.");
    }

    [Fact]
    public void RemoveMember_WhenUserIsTheOnlyManager_ShouldReturnFailureSafeguard()
    {
        // Arrange
        var project = new Project("Alpha", "Desc", null, null, _creatorId);
        // Only creator is manager

        // Act
        var result = project.RemoveMember(_creatorId);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Cannot remove the only project manager from the project.");
        project.Members.Should().HaveCount(1);
    }

    [Fact]
    public void RemoveMember_WhenMultipleManagersExist_ShouldAllowRemovalOfOneManager()
    {
        // Arrange
        var project = new Project("Alpha", "Desc", null, null, _creatorId);
        var secondManagerId = Guid.NewGuid();
        project.AddMember(secondManagerId, ProjectRole.Manager);

        // Act
        var result = project.RemoveMember(_creatorId);

        // Assert
        result.IsSuccess.Should().BeTrue();
        project.Members.Should().HaveCount(1);
        project.Members.First().UserId.Should().Be(secondManagerId);
    }

    [Fact]
    public void SetStatus_WhenArchived_ShouldUpdateStatusAndMarkArchived()
    {
        // Arrange
        var project = new Project("Alpha", "Desc", null, null, _creatorId);

        // Act
        project.SetStatus(ProjectStatus.Archived);

        // Assert
        project.Status.Should().Be(ProjectStatus.Archived);
        project.IsArchived.Should().BeTrue();
    }
}
