using FastEndpoints;
using FastEndpoints.Swagger;
using Microsoft.AspNetCore.WebUtilities;
using WorkItemTracker.Users.Features;
using WorkItemTracker.WorkItems.Features;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddUsersModule(builder.Configuration)
    .AddWorkItemsModule(builder.Configuration);

builder.Services
    .AddFastEndpoints(options =>
    {
        // Endpoints are found only in the module assemblies the host names here.
        options.DisableAutoDiscovery = true;
        options.Assemblies = [typeof(UsersModule).Assembly, typeof(WorkItemsModule).Assembly];
    })
    .SwaggerDocument(options => options.DocumentSettings = settings =>
    {
        settings.Title = "Work Item Tracker";
        settings.Version = "v1";
    });

var app = builder.Build();

// Each module brings its own schema up to date before the first request (docs/adr/0002).
await app.Services.MigrateUsersModuleAsync();
await app.Services.MigrateWorkItemsModuleAsync();

app.UseFastEndpoints(config => config.Errors.UseProblemDetails(problemDetails =>
{
    problemDetails.IndicateErrorCode = true;
    problemDetails.TitleTransformer = details => ProblemDetailsText.TitleFor(details.Status);
    problemDetails.TypeTransformer = details => ProblemDetailsText.TypeFor(details.Status);
}));

app.UseSwaggerGen();

await app.RunAsync();

/// <summary>Visible to the integration tests, which start the service through <c>WebApplicationFactory</c>.</summary>
public partial class Program;

/// <summary>Makes the Problem Details title and type follow the status code, as the specification requires.</summary>
internal static class ProblemDetailsText
{
    public static string TitleFor(int status) => status == StatusCodes.Status400BadRequest
        ? "One or more validation errors occurred."
        : ReasonPhrases.GetReasonPhrase(status);

    public static string TypeFor(int status) => status switch
    {
        StatusCodes.Status400BadRequest => "https://www.rfc-editor.org/rfc/rfc9110#section-15.5.1",
        StatusCodes.Status404NotFound => "https://www.rfc-editor.org/rfc/rfc9110#section-15.5.5",
        StatusCodes.Status409Conflict => "https://www.rfc-editor.org/rfc/rfc9110#section-15.5.10",
        _ => "https://www.rfc-editor.org/rfc/rfc9110#section-15.6.1"
    };
}
