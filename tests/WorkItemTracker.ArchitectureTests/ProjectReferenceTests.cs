using System.Reflection;

namespace WorkItemTracker.ArchitectureTests;

/// <summary>
/// Enforces the table "Allowed project references" in docs/specification.md section 5, using the
/// references the compiler actually kept in each assembly.
/// </summary>
public sealed class ProjectReferenceTests
{
    public static TheoryData<string, string[]> AllowedReferences => new()
    {
        { "WorkItemTracker.SharedKernel", [] },
        { "WorkItemTracker.SharedKernel.Endpoints", ["WorkItemTracker.SharedKernel"] },
        { "WorkItemTracker.Users.PublicApi", [] },
        { "WorkItemTracker.Users.Domain", ["WorkItemTracker.SharedKernel"] },
        { "WorkItemTracker.Users.Infrastructure", ["WorkItemTracker.Users.Domain", "WorkItemTracker.SharedKernel"] },
        {
            "WorkItemTracker.Users.Features",
            ["WorkItemTracker.Users.Domain", "WorkItemTracker.Users.Infrastructure", "WorkItemTracker.Users.PublicApi",
             "WorkItemTracker.SharedKernel", "WorkItemTracker.SharedKernel.Endpoints"]
        },
        { "WorkItemTracker.WorkItems.Domain", ["WorkItemTracker.SharedKernel"] },
        { "WorkItemTracker.WorkItems.Infrastructure", ["WorkItemTracker.WorkItems.Domain", "WorkItemTracker.SharedKernel"] },
        {
            "WorkItemTracker.WorkItems.Features",
            ["WorkItemTracker.WorkItems.Domain", "WorkItemTracker.WorkItems.Infrastructure", "WorkItemTracker.Users.PublicApi",
             "WorkItemTracker.SharedKernel", "WorkItemTracker.SharedKernel.Endpoints"]
        }
    };

    [Theory]
    [MemberData(nameof(AllowedReferences))]
    public void Project_ReferencesOnlyAllowedProjects(string project, string[] allowed)
    {
        // Arrange
        var assembly = Assembly.Load(project);

        // Act
        var ownReferences = assembly.GetReferencedAssemblies()
            .Select(reference => reference.Name!)
            .Where(name => name.StartsWith("WorkItemTracker.", StringComparison.Ordinal));

        // Assert
        ownReferences.Except(allowed).ShouldBeEmpty($"{project} references a project it must not use.");
    }

    [Fact]
    public void Npgsql_IsReferencedOnlyByInfrastructureProjects()
    {
        // Arrange: every project of the service, the host included.
        var projects = AllowedReferences.Select(row => (string)row[0]!).Append("WorkItemTracker.Host");

        // Act
        var referencingNpgsql = projects
            .Where(project => Assembly.Load(project).GetReferencedAssemblies()
                .Any(reference => reference.Name!.StartsWith("Npgsql", StringComparison.Ordinal)))
            .Order(StringComparer.Ordinal);

        // Assert: exactly these two, so the test also fails if the tool stops seeing the references at all.
        referencingNpgsql.ShouldBe(["WorkItemTracker.Users.Infrastructure", "WorkItemTracker.WorkItems.Infrastructure"]);
    }
}
