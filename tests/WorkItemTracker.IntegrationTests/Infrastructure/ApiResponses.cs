using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace WorkItemTracker.IntegrationTests.Infrastructure;

/// <summary>Helpers that read responses the way a client of the service would.</summary>
internal static class ApiResponses
{
    // Specification section 3: title and type follow the status code.
    private static readonly Dictionary<HttpStatusCode, string> ExpectedTitles = new()
    {
        [HttpStatusCode.BadRequest] = "One or more validation errors occurred.",
        [HttpStatusCode.NotFound] = "Not Found",
        [HttpStatusCode.Conflict] = "Conflict"
    };

    private static readonly Dictionary<HttpStatusCode, string> ExpectedTypes = new()
    {
        [HttpStatusCode.BadRequest] = "https://www.rfc-editor.org/rfc/rfc9110#section-15.5.1",
        [HttpStatusCode.NotFound] = "https://www.rfc-editor.org/rfc/rfc9110#section-15.5.5",
        [HttpStatusCode.Conflict] = "https://www.rfc-editor.org/rfc/rfc9110#section-15.5.10"
    };

    public static async Task<JsonElement> ShouldBeProblemAsync(
        this HttpResponseMessage response,
        HttpStatusCode expectedStatus)
    {
        response.StatusCode.ShouldBe(expectedStatus);
        response.Content.Headers.ContentType.ShouldNotBeNull();
        response.Content.Headers.ContentType.MediaType.ShouldBe("application/problem+json");

        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        problem.GetProperty("status").GetInt32().ShouldBe((int)expectedStatus);
        problem.GetProperty("title").GetString().ShouldBe(ExpectedTitles[expectedStatus]);
        problem.GetProperty("type").GetString().ShouldBe(ExpectedTypes[expectedStatus]);

        return problem;
    }

    public static IReadOnlyList<(string Name, string? Code)> Errors(this JsonElement problem) =>
        problem.GetProperty("errors")
            .EnumerateArray()
            .Select(error => (
                error.GetProperty("name").GetString()!,
                error.TryGetProperty("code", out var code) ? code.GetString() : null))
            .ToList();
}
