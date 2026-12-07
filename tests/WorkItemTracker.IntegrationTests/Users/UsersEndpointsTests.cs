using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using WorkItemTracker.IntegrationTests.Infrastructure;

namespace WorkItemTracker.IntegrationTests.Users;

/// <summary>
/// Runs the whole service in memory. Each test class gets its own factory and therefore its own empty databases.
/// </summary>
public sealed class UsersEndpointsTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task CreateUser_WithValidUsername_Returns201WithLocation()
    {
        var response = await _client.PostAsJsonAsync("/users", new { username = "  Created.User  " });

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
        var response = await _client.PostAsJsonAsync("/users", new { username });

        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest);
        problem.Errors().ShouldContain(("username", expectedCode));
    }

    [Fact]
    public async Task CreateUser_WithoutBody_Returns400()
    {
        using var content = new StringContent("{}", System.Text.Encoding.UTF8, "application/json");

        var response = await _client.PostAsync("/users", content);

        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest);
        problem.Errors().ShouldContain(("username", "Users.UsernameEmpty"));
    }

    [Fact]
    public async Task CreateUser_WhenUsernameTakenInOtherCase_Returns409()
    {
        (await _client.PostAsJsonAsync("/users", new { username = "taken.name" })).EnsureSuccessStatusCode();

        var response = await _client.PostAsJsonAsync("/users", new { username = "TAKEN.name" });

        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.Conflict);
        problem.GetProperty("title").GetString().ShouldBe("Conflict");
        problem.Errors().ShouldContain(("generalErrors", "Users.UsernameTaken"));
    }

    [Fact]
    public async Task GetUser_AfterCreate_ReturnsSameUser()
    {
        var createResponse = await _client.PostAsJsonAsync("/users", new { username = "Round.Trip" });
        var created = await createResponse.Content.ReadFromJsonAsync<UserBody>();

        var response = await _client.GetAsync(createResponse.Headers.Location);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var user = await response.Content.ReadFromJsonAsync<UserBody>();
        user.ShouldBe(created);
    }

    [Fact]
    public async Task GetUser_Unknown_Returns404()
    {
        var response = await _client.GetAsync($"/users/{Guid.NewGuid()}");

        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.NotFound);
        problem.GetProperty("title").GetString().ShouldBe("Not Found");
        problem.Errors().ShouldContain(("generalErrors", "Users.NotFound"));
    }

    [Fact]
    public async Task GetUser_MalformedId_Returns400()
    {
        var response = await _client.GetAsync("/users/not-a-guid");

        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest);
        problem.Errors().Select(error => error.Name).ShouldContain("id");
    }

    [Fact]
    public async Task GetUser_EmptyId_Returns400()
    {
        var response = await _client.GetAsync($"/users/{Guid.Empty}");

        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest);
        problem.Errors().ShouldContain(("id", "Users.IdEmpty"));
    }

    private sealed record UserBody(Guid Id, string Username);
}
