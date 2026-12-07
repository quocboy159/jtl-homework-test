using System.Security.Claims;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using FluentValidation;
using Shipments.Api.After;
using Shipments.Api.Shared;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<ShipmentService>();
builder.Services.AddAuthentication().AddJwtBearer();
builder.Services.AddAuthorizationBuilder()
    .AddPolicy(ShipmentPolicies.Write, policy => policy.RequireRole("dispatcher"));
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy(ShipmentPolicies.WritesRateLimit, httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "anonymous",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = 100, Window = TimeSpan.FromMinutes(1) }));
});
builder.Services.AddOutputCache(options =>
    options.AddPolicy(ShipmentPolicies.TrackingCache, policy => policy.Expire(TimeSpan.FromSeconds(30))));
builder.Services.AddOpenApi();

// ProblemDetails bodies for empty 4xx results and binding failures, as [ApiController] wrote them.
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<BadRequestExceptionHandler>();
builder.Services.Configure<RouteHandlerOptions>(o => o.ThrowOnBadRequest = true);

// MVC stays until the last controller is gone. Its JSON options don't apply to Minimal APIs.
builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// DataAnnotations on Minimal API parameters (.NET 10). FluentValidation goes through ValidationFilter<T>.
builder.Services.AddValidation();
builder.Services.AddValidatorsFromAssemblyContaining<Program>();
builder.Services.AddEndpointModules(typeof(Program).Assembly);

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.UseOutputCache();

app.MapOpenApi();
app.MapControllers();
app.MapEndpointModules();

app.Run();
