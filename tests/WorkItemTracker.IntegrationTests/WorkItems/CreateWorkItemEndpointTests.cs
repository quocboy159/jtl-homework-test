using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using WorkItemTracker.IntegrationTests.Infrastructure;

namespace WorkItemTracker.IntegrationTests.WorkItems;

public sealed class CreateWorkItemEndpointTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task CreateWorkItem_ForExistingUser_Returns201()
    {
        // Arrange
        var assigneeId = await _client.CreateUserAsync("work.owner");
        var before = DateTimeOffset.UtcNow;

        // Act
        var response = await _client.PostAsJsonAsync(
            "/work-items",
            new { name = "  Write the report  ", assigneeId });

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        response.Headers.Location.ShouldBeNull();
        var workItem = await response.Content.ReadFromJsonAsync<WorkItemBody>();
        workItem.ShouldNotBeNull();
        workItem.Id.ShouldNotBe(Guid.Empty);
        workItem.Name.ShouldBe("Write the report");
        workItem.AssigneeId.ShouldBe(assigneeId);
        workItem.CreatedAtUtc.Offset.ShouldBe(TimeSpan.Zero);
        workItem.CreatedAtUtc.ShouldBeInRange(before, DateTimeOffset.UtcNow);
    }

    [Fact]
    public async Task CreateWorkItem_WithInvalidInput_Returns400()
    {
        // Arrange
        var body = new { name = "   ", assigneeId = Guid.Empty };

        // Act
        var response = await _client.PostAsJsonAsync("/work-items", body);

        // Assert
        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest);
        problem.Errors().ShouldContain(("name", "WorkItems.NameEmpty"));
        problem.Errors().ShouldContain(("assigneeId", "WorkItems.AssigneeEmpty"));
    }

    [Fact]
    public async Task CreateWorkItem_WithTooLongName_Returns400()
    {
        // Arrange
        var assigneeId = await _client.CreateUserAsync("long.name.owner");

        // Act
        var response = await _client.PostAsJsonAsync(
            "/work-items",
            new { name = new string('a', 201), assigneeId });

        // Assert
        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest);
        problem.Errors().ShouldContain(("name", "WorkItems.NameTooLong"));
    }

    [Fact]
    public async Task CreateWorkItem_WithoutAssignee_Returns400()
    {
        // Arrange
        var body = new { name = "Write the report" };

        // Act
        var response = await _client.PostAsJsonAsync("/work-items", body);

        // Assert
        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest);
        problem.Errors().ShouldContain(("assigneeId", "WorkItems.AssigneeEmpty"));
    }

    [Fact]
    public async Task CreateWorkItem_WithoutName_Returns400()
    {
        // Arrange
        var assigneeId = await _client.CreateUserAsync("no.name.owner");

        // Act
        var response = await _client.PostAsJsonAsync("/work-items", new { assigneeId });

        // Assert
        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest);
        problem.Errors().ShouldContain(("name", "WorkItems.NameEmpty"));
    }

    [Fact]
    public async Task CreateWorkItem_WithMalformedAssigneeId_Returns400()
    {
        // Arrange
        using var content = new StringContent(
            """{ "name": "Write the report", "assigneeId": "not-a-guid" }""",
            System.Text.Encoding.UTF8,
            "application/json");

        // Act
        var response = await _client.PostAsync("/work-items", content);

        // Assert: the JSON reader rejects the value before any rule runs, so the error has a name but no code.
        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest);
        problem.Errors().Select(error => error.Name).ShouldContain("assigneeId");
    }

    [Fact]
    public async Task CreateWorkItem_ForUnknownAssignee_Returns404()
    {
        // Arrange
        var unknownUser = Guid.NewGuid();

        // Act
        var response = await _client.PostAsJsonAsync(
            "/work-items",
            new { name = "Write the report", assigneeId = unknownUser });

        // Assert
        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.NotFound);
        problem.Errors().ShouldContain(("generalErrors", "WorkItems.AssigneeNotFound"));
    }

    private sealed record WorkItemBody(Guid Id, string Name, Guid AssigneeId, DateTimeOffset CreatedAtUtc);
}
