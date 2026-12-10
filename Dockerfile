# Build with the .NET 8 SDK and run on the .NET 8 ASP.NET Core runtime, matching the net8.0 target.
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /source

# Restore first, from the project files only, so the layer is cached until a project or package changes.
COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/Shared/WorkItemTracker.SharedKernel/*.csproj src/Shared/WorkItemTracker.SharedKernel/
COPY src/Shared/WorkItemTracker.SharedKernel.Endpoints/*.csproj src/Shared/WorkItemTracker.SharedKernel.Endpoints/
COPY src/Modules/Users/WorkItemTracker.Users.Domain/*.csproj src/Modules/Users/WorkItemTracker.Users.Domain/
COPY src/Modules/Users/WorkItemTracker.Users.Infrastructure/*.csproj src/Modules/Users/WorkItemTracker.Users.Infrastructure/
COPY src/Modules/Users/WorkItemTracker.Users.Features/*.csproj src/Modules/Users/WorkItemTracker.Users.Features/
COPY src/Modules/Users/WorkItemTracker.Users.PublicApi/*.csproj src/Modules/Users/WorkItemTracker.Users.PublicApi/
COPY src/Modules/WorkItems/WorkItemTracker.WorkItems.Domain/*.csproj src/Modules/WorkItems/WorkItemTracker.WorkItems.Domain/
COPY src/Modules/WorkItems/WorkItemTracker.WorkItems.Infrastructure/*.csproj src/Modules/WorkItems/WorkItemTracker.WorkItems.Infrastructure/
COPY src/Modules/WorkItems/WorkItemTracker.WorkItems.Features/*.csproj src/Modules/WorkItems/WorkItemTracker.WorkItems.Features/
COPY src/Host/WorkItemTracker.Host/*.csproj src/Host/WorkItemTracker.Host/
RUN dotnet restore src/Host/WorkItemTracker.Host/WorkItemTracker.Host.csproj

COPY src/ src/
RUN dotnet publish src/Host/WorkItemTracker.Host/WorkItemTracker.Host.csproj \
    --configuration Release --no-restore --output /app

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
COPY --from=build /app ./
# The .NET 8 images listen on port 8080 and run as the non-root "app" user.
USER app
EXPOSE 8080
ENTRYPOINT ["dotnet", "WorkItemTracker.Host.dll"]
