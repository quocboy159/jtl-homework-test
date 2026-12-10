using NetArchTest.Rules;

namespace WorkItemTracker.ArchitectureTests;

/// <summary>Layer rules inside a module: the domain stays free of web and database code.</summary>
public sealed class LayerTests
{
    private static readonly string[] WebAndDatabase =
    [
        "FastEndpoints",
        "FluentValidation",
        "Microsoft.AspNetCore",
        "Microsoft.EntityFrameworkCore",
        "Npgsql"
    ];

    [Fact]
    public void Domain_DoesNotDependOnWebOrDatabase()
    {
        // Act and assert
        ModuleBoundaryTests.AssertNoDependency(Modules.UsersDomain, WebAndDatabase);
        ModuleBoundaryTests.AssertNoDependency(Modules.WorkItemsDomain, WebAndDatabase);
    }

    [Fact]
    public void SharedKernel_DoesNotDependOnWebOrDatabase()
    {
        // Act and assert
        ModuleBoundaryTests.AssertNoDependency(Modules.SharedKernel, WebAndDatabase);
    }

    [Fact]
    public void Infrastructure_DoesNotDependOnWeb()
    {
        // Act and assert
        ModuleBoundaryTests.AssertNoDependency(Modules.UsersInfrastructure, "FastEndpoints", "Microsoft.AspNetCore");
        ModuleBoundaryTests.AssertNoDependency(Modules.WorkItemsInfrastructure, "FastEndpoints", "Microsoft.AspNetCore");
    }

    [Fact]
    public void Handlers_DoNotDependOnWeb()
    {
        // Arrange
        var featureAssemblies = new[] { Modules.UsersFeatures, Modules.WorkItemsFeatures };

        // Act
        var results = featureAssemblies
            .Select(assembly => Types.InAssembly(assembly)
                .That().HaveNameEndingWith("Handler")
                .ShouldNot().HaveDependencyOnAny("FastEndpoints", "Microsoft.AspNetCore")
                .GetResult())
            .ToList();

        // Assert
        foreach (var result in results)
        {
            result.IsSuccessful.ShouldBeTrue(ModuleBoundaryTests.Describe(result));
        }
    }
}
