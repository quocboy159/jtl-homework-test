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
        "Microsoft.EntityFrameworkCore"
    ];

    [Fact]
    public void Domain_DoesNotDependOnWebOrDatabase()
    {
        ModuleBoundaryTests.AssertNoDependency(Modules.UsersDomain, WebAndDatabase);
        ModuleBoundaryTests.AssertNoDependency(Modules.WorkItemsDomain, WebAndDatabase);
    }

    [Fact]
    public void SharedKernel_DoesNotDependOnWebOrDatabase()
    {
        ModuleBoundaryTests.AssertNoDependency(Modules.SharedKernel, WebAndDatabase);
    }

    [Fact]
    public void Infrastructure_DoesNotDependOnWeb()
    {
        ModuleBoundaryTests.AssertNoDependency(Modules.UsersInfrastructure, "FastEndpoints", "Microsoft.AspNetCore");
        ModuleBoundaryTests.AssertNoDependency(Modules.WorkItemsInfrastructure, "FastEndpoints", "Microsoft.AspNetCore");
    }

    [Fact]
    public void Handlers_DoNotDependOnWeb()
    {
        foreach (var assembly in new[] { Modules.UsersFeatures, Modules.WorkItemsFeatures })
        {
            var result = Types.InAssembly(assembly)
                .That().HaveNameEndingWith("Handler")
                .ShouldNot().HaveDependencyOnAny("FastEndpoints", "Microsoft.AspNetCore")
                .GetResult();

            result.IsSuccessful.ShouldBeTrue(ModuleBoundaryTests.Describe(result));
        }
    }
}
