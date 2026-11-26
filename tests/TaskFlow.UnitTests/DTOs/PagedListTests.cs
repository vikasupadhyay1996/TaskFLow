using FluentAssertions;
using TaskFlow.Api.DTOs;
using Xunit;

namespace TaskFlow.UnitTests.DTOs;

public class PagedListTests
{
    [Fact]
    public void Constructor_WhenGivenItemsAndTotals_ShouldCalculatePaginationMetadataCorrectly()
    {
        // Arrange
        var items = new List<string> { "Project 1", "Project 2", "Project 3" };
        int totalCount = 10;
        int page = 1;
        int pageSize = 3;

        // Act
        var pagedList = new PagedList<string>(items, totalCount, page, pageSize);

        // Assert
        pagedList.Items.Should().BeEquivalentTo(items);
        pagedList.Page.Should().Be(1);
        pagedList.PageSize.Should().Be(3);
        pagedList.TotalCount.Should().Be(10);
        pagedList.TotalPages.Should().Be(4); // 10 / 3 = 3.33 -> 4 pages
        pagedList.HasPreviousPage.Should().BeFalse();
        pagedList.HasNextPage.Should().BeTrue();
    }

    [Fact]
    public void HasPreviousPage_WhenOnSecondPage_ShouldBeTrue()
    {
        // Arrange & Act
        var pagedList = new PagedList<string>(new List<string>(), totalCount: 10, page: 2, pageSize: 5);

        // Assert
        pagedList.HasPreviousPage.Should().BeTrue();
        pagedList.HasNextPage.Should().BeFalse();
    }
}
