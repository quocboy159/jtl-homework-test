using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using WorkItemTracker.IntegrationTests.Infrastructure;

namespace WorkItemTracker.IntegrationTests.WorkItems;

/// <summary>
/// Replaces the clock of the running service, so the test decides the creation times and can prove
/// the order comes from the creation time and not from the order of the requests.
/// </summary>
public sealed class ListWorkItemsEndpointTests : IClassFixture<WorkItemTrackerFactory>
{
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 7, 9, 0, 0, TimeSpan.Zero));
    private readonly HttpClient _client;

    public ListWorkItemsEndpointTests(WorkItemTrackerFactory factory) =>
        _client = factory
            .WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
                services.AddSingleton<TimeProvider>(_clock)))
            .CreateClient();

    [Fact]
    public async Task ListWorkItems_ReturnsOnlyAssigneesItemsInOrder()
    {
        // Arrange
        var alice = await _client.CreateUserAsync("list.alice");
        var bob = await _client.CreateUserAsync("list.bob");
        var start = _clock.GetUtcNow();
        var aliceLater = await CreateWorkItemAtAsync("Alice later", alice, start.AddMinutes(2));
        await CreateWorkItemAtAsync("Bob only", bob, start.AddMinutes(1));
        var aliceEarlier = await CreateWorkItemAtAsync("Alice earlier", alice, start);

        // Act
        var response = await _client.GetAsync($"/work-items?assigneeId={alice}");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var workItems = await response.Content.ReadFromJsonAsync<List<WorkItemBody>>();
        workItems.ShouldNotBeNull();
        workItems.ShouldBe([aliceEarlier, aliceLater]);
        workItems[0].CreatedAtUtc.ShouldBe(start);
        workItems[1].CreatedAtUtc.ShouldBe(start.AddMinutes(2));
    }

    [Fact]
    public async Task ListWorkItems_WithSameCreationTime_OrdersByIdentifier()
    {
        // Arrange
        var assignee = await _client.CreateUserAsync("list.ties");
        var sameInstant = _clock.GetUtcNow().AddHours(2);
        List<WorkItemBody> created =
        [
            await CreateWorkItemAtAsync("Tie one", assignee, sameInstant),
            await CreateWorkItemAtAsync("Tie two", assignee, sameInstant),
            await CreateWorkItemAtAsync("Tie three", assignee, sameInstant),
        ];

        // Act
        var response = await _client.GetAsync($"/work-items?assigneeId={assignee}");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var workItems = await response.Content.ReadFromJsonAsync<List<WorkItemBody>>();
        workItems.ShouldNotBeNull();
        workItems.ShouldBe(created.OrderBy(workItem => workItem.Id).ToList());
    }

    [Fact]
    public async Task ListWorkItems_WhenClockHasTicksBelowOneMicrosecond_ReturnsCreationTimeAsCreated()
    {
        // Arrange
        var assignee = await _client.CreateUserAsync("list.precise");
        var created = await CreateWorkItemAtAsync("Precise", assignee, _clock.GetUtcNow().AddHours(1).AddTicks(7));

        // Act
        var response = await _client.GetAsync($"/work-items?assigneeId={assignee}");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var workItems = await response.Content.ReadFromJsonAsync<List<WorkItemBody>>();
        workItems.ShouldNotBeNull();
        workItems.ShouldBe([created]);
        (created.CreatedAtUtc.Ticks % TimeSpan.TicksPerMicrosecond).ShouldBe(0);
    }

    [Fact]
    public async Task ListWorkItems_ForUserWithoutItems_ReturnsEmptyList()
    {
        // Arrange
        var userWithoutWork = await _client.CreateUserAsync("list.idle");

        // Act
        var response = await _client.GetAsync($"/work-items?assigneeId={userWithoutWork}");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var workItems = await response.Content.ReadFromJsonAsync<List<WorkItemBody>>();
        workItems.ShouldNotBeNull();
        workItems.ShouldBeEmpty();
    }

    [Fact]
    public async Task ListWorkItems_ForUnknownUser_Returns404()
    {
        // Arrange
        var unknownUser = Guid.NewGuid();

        // Act
        var response = await _client.GetAsync($"/work-items?assigneeId={unknownUser}");

        // Assert
        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.NotFound);
        problem.Errors().ShouldContain(("generalErrors", "WorkItems.AssigneeNotFound"));
    }

    [Fact]
    public async Task ListWorkItems_WithoutAssigneeId_Returns400()
    {
        // Act
        var response = await _client.GetAsync("/work-items");

        // Assert
        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest);
        problem.Errors().ShouldContain(("assigneeId", "WorkItems.AssigneeEmpty"));
    }

    [Fact]
    public async Task ListWorkItems_WithEmptyAssigneeId_Returns400()
    {
        // Act
        var response = await _client.GetAsync($"/work-items?assigneeId={Guid.Empty}");

        // Assert
        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest);
        problem.Errors().ShouldContain(("assigneeId", "WorkItems.AssigneeEmpty"));
    }

    [Fact]
    public async Task ListWorkItems_WithMalformedAssigneeId_Returns400()
    {
        // Act
        var response = await _client.GetAsync("/work-items?assigneeId=not-a-guid");

        // Assert
        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest);
        problem.Errors().Select(error => error.Name).ShouldContain("assigneeId");
    }

    private async Task<WorkItemBody> CreateWorkItemAtAsync(string name, Guid assigneeId, DateTimeOffset createdAtUtc)
    {
        _clock.AdjustTime(createdAtUtc); // unlike SetUtcNow, this may move the clock backwards
        var response = await _client.PostAsJsonAsync("/work-items", new { name, assigneeId });
        response.StatusCode.ShouldBe(HttpStatusCode.Created);

        return (await response.Content.ReadFromJsonAsync<WorkItemBody>())!;
    }

    private sealed record WorkItemBody(Guid Id, string Name, Guid AssigneeId, DateTimeOffset CreatedAtUtc);
}
