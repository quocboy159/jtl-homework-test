// Aspire AppHost (Aspire 13.6.5, no Dapr hosting package). Each service gets a "dapr run" sidecar as a
// plain executable, loading the SAME component folder as local "dapr run". The component reads the broker
// connection from an env var (envRef), so it points at the RabbitMQ container Aspire started.
//
//   var rabbitMq = builder.AddRabbitMQ("RabbitMq").WithImageTag("3-management");
//   var appApiToken = builder.AddParameter("dapr-app-api-token", secret: true);   // user secrets
//   var componentsPath = Path.GetFullPath(Path.Combine(builder.AppHostDirectory, "..", "..", "dapr", "components"));
//
//   var stockService = builder.AddProject<Projects.StockService_Host>("stock-service")
//       .WithReference(rabbitMq).WaitFor(rabbitMq)
//       .WithDaprRunSidecar("stock-service", daprHttpPort: 3501, daprGrpcPort: 50002, componentsPath, rabbitMq, appApiToken);
//
//   var shipmentService = builder.AddProject<Projects.ShipmentService_Host>("shipment-service")
//       .WithDaprRunSidecar("shipment-service", daprHttpPort: 3502, daprGrpcPort: 50003, componentsPath, rabbitMq, appApiToken);
//
// CommunityToolkit.Aspire.Hosting.Dapr 13.0.0 (the only stable 13.x, checked Nov 2026) can't hand Aspire's
// RabbitMQ to a component yet: see references/running.md before using WithDaprSidecar.
namespace Aspire.Hosting;

public static class DaprRunSidecarExtensions
{
    public const string RabbitMqConnectionVariable = "PUBSUB_RABBITMQ_CONNECTION";

    public static IResourceBuilder<ProjectResource> WithDaprRunSidecar(
        this IResourceBuilder<ProjectResource> project,
        string appId,
        int daprHttpPort,
        int daprGrpcPort,
        string componentsPath,
        IResourceBuilder<RabbitMQServerResource> rabbitMq,
        IResourceBuilder<ParameterResource> appApiToken)
    {
        // DaprClient in the app finds its own sidecar through these.
        project
            .WithEnvironment("DAPR_HTTP_PORT", daprHttpPort.ToString(System.Globalization.CultureInfo.InvariantCulture))
            .WithEnvironment("DAPR_GRPC_PORT", daprGrpcPort.ToString(System.Globalization.CultureInfo.InvariantCulture))
            .WithEnvironment("APP_API_TOKEN", appApiToken);

        project.ApplicationBuilder
            .AddExecutable(
                $"{appId}-dapr",
                "dapr",
                project.ApplicationBuilder.AppHostDirectory,
                "run",
                "--app-id", appId,
                "--dapr-http-port", daprHttpPort.ToString(System.Globalization.CultureInfo.InvariantCulture),
                "--dapr-grpc-port", daprGrpcPort.ToString(System.Globalization.CultureInfo.InvariantCulture),
                "--resources-path", componentsPath,
                "--scheduler-host-address", "")
            .WithArgs(context =>
            {
                // The app's plain HTTP endpoint. Never the HTTPS one.
                context.Args.Add("--app-port");
                context.Args.Add(project.GetEndpoint("http").Property(EndpointProperty.Port));
            })
            .WithEnvironment(RabbitMqConnectionVariable, rabbitMq.Resource.ConnectionStringExpression)
            .WithEnvironment("APP_API_TOKEN", appApiToken)
            .WithParentRelationship(project)
            .WaitFor(rabbitMq)
            .WaitFor(project);

        return project;
    }
}
