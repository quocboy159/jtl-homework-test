using System.Net.Http.Json;

namespace WorkItemTracker.IntegrationTests.Infrastructure;

/// <summary>Short-cuts for setting up data through the public endpoints, the way a client would.</summary>
internal static class ApiClient
{
    public static async Task<Guid> CreateUserAsync(this HttpClient client, string username)
    {
        var response = await client.PostAsJsonAsync("/users", new { username });
        response.EnsureSuccessStatusCode();
        var user = await response.Content.ReadFromJsonAsync<IdBody>();

        return user!.Id;
    }

    private sealed record IdBody(Guid Id);
}
