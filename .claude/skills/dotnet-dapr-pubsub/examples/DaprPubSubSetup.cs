using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace Stocks.Host;

// Program.cs of a service that publishes and/or subscribes:
//   builder.Services.AddDaprPubSub();
//   ...
//   app.UseAuthentication(); app.UseAuthorization();
//   app.UseDaprSubscriber();   // UseCloudEvents + MapSubscribeHandler
//   app.MapRestoreStockSubscriber(DaprPubSubSetup.SidecarPolicy);
public static class DaprPubSubSetup
{
    public const string SidecarPolicy = "dapr-sidecar";

    public static IServiceCollection AddDaprPubSub(this IServiceCollection services)
    {
        services.AddDaprClient();

        // App API token: the sidecar sends "dapr-api-token: <APP_API_TOKEN>" on every call to the app.
        // AddDapr() reads APP_API_TOKEN; the policy accepts only requests that carry it.
        // The default scheme (JWT bearer) stays as it is for user endpoints.
        services.AddAuthentication().AddDapr();
        services.AddAuthorization(options => options.AddDapr(SidecarPolicy));

        return services;
    }

    public static WebApplication UseDaprSubscriber(this WebApplication app)
    {
        // Unwraps the CloudEvent envelope so the endpoint binds the event itself, not the envelope.
        app.UseCloudEvents();

        // GET /dapr/subscribe: the sidecar reads the [Topic]/WithTopic subscriptions from it at startup.
        // Keep it anonymous; a fallback policy that requires a user would hide every subscription.
        app.MapSubscribeHandler();

        return app;
    }
}
