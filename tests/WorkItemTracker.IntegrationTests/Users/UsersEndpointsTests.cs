using System.Net;
using System.Net.Http.Json;
using WorkItemTracker.IntegrationTests.Infrastructure;

namespace WorkItemTracker.IntegrationTests.Users;

/// <summary>
/// Runs the whole service against PostgreSQL. Each test class gets its own factory and therefore its own empty database.
/// </summary>
public sealed class UsersEndpointsTests(WorkItemTrackerFactory factory)
    : IClassFixture<WorkItemTrackerFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task CreateUser_WithValidUsername_Returns201WithLocation()
    {
        // Arrange
        var body = new { username = "  Created.User  " };

        // Act
        var response = await _client.PostAsJsonAsync("/users", body);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var user = await response.Content.ReadFromJsonAsync<UserBody>();
        user.ShouldNotBeNull();
        user.Id.ShouldNotBe(Guid.Empty);
        user.Username.ShouldBe("Created.User");
        response.Headers.Location.ShouldNotBeNull();
        response.Headers.Location.OriginalString.ShouldBe($"/users/{user.Id}");
    }

    [Theory]
    [InlineData("", "Users.UsernameEmpty")]
    [InlineData("   ", "Users.UsernameEmpty")]
    [InlineData("ab", "Users.UsernameLength")]
    [InlineData("abcdefghijklmnopqrstuvwxyz0123456", "Users.UsernameLength")]
    [InlineData("bad name", "Users.UsernameCharacters")]
    [InlineData("аlice", "Users.UsernameCharacters")] // Cyrillic "а" that looks like the Latin "a"
    public async Task CreateUser_WithInvalidUsername_Returns400(string username, string expectedCode)
    {
        // Act
        var response = await _client.PostAsJsonAsync("/users", new { username });

        // Assert
        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest);
        problem.Errors().ShouldContain(("username", expectedCode));
    }

    [Fact]
    public async Task CreateUser_WithoutBody_Returns400()
    {
        // Arrange
        using var content = new StringContent("{}", System.Text.Encoding.UTF8, "application/json");

        // Act
        var response = await _client.PostAsync("/users", content);

        // Assert
        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest);
        problem.Errors().ShouldContain(("username", "Users.UsernameEmpty"));
    }

    [Fact]
    public async Task CreateUser_WhenUsernameTakenInOtherCase_Returns409()
    {
        // Arrange
        (await _client.PostAsJsonAsync("/users", new { username = "taken.name" })).EnsureSuccessStatusCode();

        // Act
        var response = await _client.PostAsJsonAsync("/users", new { username = "TAKEN.name" });

        // Assert
        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.Conflict);
        problem.GetProperty("title").GetString().ShouldBe("Conflict");
        problem.Errors().ShouldContain(("generalErrors", "Users.UsernameTaken"));
    }

    [Fact]
    public async Task CreateUser_WhenSameUsernameSentConcurrently_ReturnsOneCreatedAndOneConflict()
    {
        // Arrange: many pairs, so that in some of them both requests pass the handler's check before either saves.
        var pairs = Enumerable.Range(0, 20).Select(index => (First: $"race.{index}", Second: $"RACE.{index}")).ToList();

        // Act
        var responses = await Task.WhenAll(pairs.Select(pair => Task.WhenAll(
            _client.PostAsJsonAsync("/users", new { username = pair.First }),
            _client.PostAsJsonAsync("/users", new { username = pair.Second }))));

        // Assert
        foreach (var pair in responses)
        {
            pair.Select(response => response.StatusCode).Order().ShouldBe([HttpStatusCode.Created, HttpStatusCode.Conflict]);
            var problem = await pair.Single(response => response.StatusCode == HttpStatusCode.Conflict)
                .ShouldBeProblemAsync(HttpStatusCode.Conflict);
            problem.Errors().ShouldContain(("generalErrors", "Users.UsernameTaken"));
        }
    }

    [Fact]
    public async Task GetUser_AfterHostRestart_ReturnsSameUser()
    {
        // Arrange: one host creates the user and stops; a new host starts on the same database.
        UserBody? created;
        await using (var firstHost = factory.WithWebHostBuilder(_ => { }))
        {
            var createResponse = await firstHost.CreateClient().PostAsJsonAsync("/users", new { username = "Survives.Restart" });
            createResponse.EnsureSuccessStatusCode();
            created = await createResponse.Content.ReadFromJsonAsync<UserBody>();
        }

        created.ShouldNotBeNull();
        await using var secondHost = factory.WithWebHostBuilder(_ => { });

        // Act
        var response = await secondHost.CreateClient().GetAsync($"/users/{created.Id}");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var user = await response.Content.ReadFromJsonAsync<UserBody>();
        user.ShouldBe(created);
    }

    [Fact]
    public async Task GetUser_AfterCreate_ReturnsSameUser()
    {
        // Arrange
        var createResponse = await _client.PostAsJsonAsync("/users", new { username = "Round.Trip" });
        var created = await createResponse.Content.ReadFromJsonAsync<UserBody>();

        // Act
        var response = await _client.GetAsync(createResponse.Headers.Location);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var user = await response.Content.ReadFromJsonAsync<UserBody>();
        user.ShouldBe(created);
    }

    [Fact]
    public async Task GetUser_Unknown_Returns404()
    {
        // Arrange
        var unknownId = Guid.NewGuid();

        // Act
        var response = await _client.GetAsync($"/users/{unknownId}");

        // Assert
        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.NotFound);
        problem.GetProperty("title").GetString().ShouldBe("Not Found");
        problem.Errors().ShouldContain(("generalErrors", "Users.NotFound"));
    }

    [Fact]
    public async Task GetUser_MalformedId_Returns400()
    {
        // Act
        var response = await _client.GetAsync("/users/not-a-guid");

        // Assert
        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest);
        problem.Errors().Select(error => error.Name).ShouldContain("id");
    }

    [Fact]
    public async Task GetUser_EmptyId_Returns400()
    {
        // Act
        var response = await _client.GetAsync($"/users/{Guid.Empty}");

        // Assert
        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest);
        problem.Errors().ShouldContain(("id", "Users.IdEmpty"));
    }

    private sealed record UserBody(Guid Id, string Username);
}
