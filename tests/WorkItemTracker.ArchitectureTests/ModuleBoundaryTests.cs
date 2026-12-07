using System.Reflection;
using NetArchTest.Rules;
using WorkItemTracker.Users.PublicApi;

namespace WorkItemTracker.ArchitectureTests;

/// <summary>Module boundaries from docs/architecture.md section 1, checked type by type.</summary>
public sealed class ModuleBoundaryTests
{
    [Fact]
    public void WorkItems_UsesNothingFromUsersExceptPublicApi()
    {
        // Act and assert
        foreach (var assembly in Modules.WorkItems)
        {
            AssertNoDependency(
                assembly,
                "WorkItemTracker.Users.Domain",
                "WorkItemTracker.Users.Infrastructure",
                "WorkItemTracker.Users.Features");
        }
    }

    [Fact]
    public void Users_UsesNothingFromWorkItems()
    {
        // Act and assert
        foreach (var assembly in Modules.Users)
        {
            AssertNoDependency(assembly, "WorkItemTracker.WorkItems");
        }
    }

    [Fact]
    public void SharedKernel_KnowsNoModule()
    {
        // Act and assert
        AssertNoDependency(Modules.SharedKernel, "WorkItemTracker.Users", "WorkItemTracker.WorkItems");
        AssertNoDependency(Modules.SharedKernelEndpoints, "WorkItemTracker.Users", "WorkItemTracker.WorkItems");
    }

    [Fact]
    public void UsersPublicApi_DependsOnNoOtherUsersProject()
    {
        // Act and assert
        AssertNoDependency(
            Modules.UsersPublicApi,
            "WorkItemTracker.Users.Domain",
            "WorkItemTracker.Users.Infrastructure",
            "WorkItemTracker.Users.Features");
    }

    [Fact]
    public void UsersModuleApiImplementation_IsInternalAndSealed()
    {
        // Act
        var result = Types.InAssembly(Modules.UsersFeatures)
            .That().ImplementInterface(typeof(IUsersModuleApi))
            .Should().NotBePublic()
            .And().BeSealed()
            .GetResult();

        // Assert
        result.IsSuccessful.ShouldBeTrue(Describe(result));
    }

    [Fact]
    public void ModuleInternals_AreNotPublic()
    {
        // Endpoints, validators and handlers are reached through FastEndpoints and the module registration only.
        // Arrange
        var featureAssemblies = new[] { Modules.UsersFeatures, Modules.WorkItemsFeatures };

        // Act
        var results = featureAssemblies
            .Select(assembly => Types.InAssembly(assembly)
                .That().HaveNameEndingWith("Endpoint")
                .Or().HaveNameEndingWith("Validator")
                .Or().HaveNameEndingWith("Handler")
                .Should().NotBePublic()
                .And().BeSealed()
                .GetResult())
            .ToList();

        // Assert
        foreach (var result in results)
        {
            result.IsSuccessful.ShouldBeTrue(Describe(result));
        }
    }

    [Fact]
    public void DependencyCheck_FindsTheKnownCallFromWorkItemsToUsers()
    {
        // Guards the other tests: if the tool could not see dependencies, every "no dependency" rule would pass.
        // Arrange: a filter that matches no type also passes, so the type must be found first.
        Types.InAssembly(Modules.WorkItemsFeatures).That().HaveName("CreateWorkItemCommandHandler")
            .GetTypes().Count().ShouldBe(1);

        // Act
        var result = Types.InAssembly(Modules.WorkItemsFeatures)
            .That().HaveName("CreateWorkItemCommandHandler")
            .Should().HaveDependencyOn("WorkItemTracker.Users.PublicApi")
            .GetResult();

        // Assert
        result.IsSuccessful.ShouldBeTrue(Describe(result));
    }

    internal static void AssertNoDependency(Assembly assembly, params string[] forbidden)
    {
        var result = Types.InAssembly(assembly).ShouldNot().HaveDependencyOnAny(forbidden).GetResult();

        result.IsSuccessful.ShouldBeTrue($"{assembly.GetName().Name}: {Describe(result)}");
    }

    internal static string Describe(TestResult result) =>
        result.IsSuccessful ? "ok" : "failing types: " + string.Join(", ", result.FailingTypeNames ?? []);
}
