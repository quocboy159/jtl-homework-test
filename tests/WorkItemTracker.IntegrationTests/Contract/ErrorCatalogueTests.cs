using System.Reflection;
using System.Text.RegularExpressions;
using WorkItemTracker.SharedKernel.Endpoints;
using WorkItemTracker.SharedKernel.Results;
using WorkItemTracker.Users.Domain;
using WorkItemTracker.WorkItems.Domain;

namespace WorkItemTracker.IntegrationTests.Contract;

/// <summary>
/// Reads the error catalogue in docs/specification.md section 3 and checks every error in the code against it:
/// same code, same status, same message. A message changed in one place only fails this test.
/// </summary>
public sealed partial class ErrorCatalogueTests
{
    private const string SampleUsername = "alice";
    private static readonly Guid SampleId = Guid.Parse("3f2a1c9e-7b4d-4e8a-9c1f-2d6b8e0a5f13");

    /// <summary>Every error the code can return. Errors built by a method get sample values.</summary>
    private static readonly Error[] ErrorsInCode =
    [
        UserErrors.UsernameEmpty,
        UserErrors.UsernameLength,
        UserErrors.UsernameCharacters,
        UserErrors.IdEmpty,
        UserErrors.UsernameTaken(Username.Create(SampleUsername).Value),
        UserErrors.NotFound(new UserId(SampleId)),
        WorkItemErrors.NameEmpty,
        WorkItemErrors.NameTooLong,
        WorkItemErrors.AssigneeEmpty,
        WorkItemErrors.AssigneeNotFound(SampleId)
    ];

    [Fact]
    public void Catalogue_ListsExactlyTheErrorsInCode()
    {
        // Act
        var catalogue = ReadCatalogue();

        // Assert
        catalogue.Keys.OrderBy(code => code).ShouldBe(ErrorsInCode.Select(error => error.Code).OrderBy(code => code));
    }

    [Fact]
    public void Catalogue_MatchesStatusAndMessageOfEveryError()
    {
        // Act
        var catalogue = ReadCatalogue();

        // Assert
        foreach (var error in ErrorsInCode)
        {
            var (status, message) = catalogue[error.Code];
            var expectedMessage = message
                .Replace("{username}", SampleUsername, StringComparison.Ordinal)
                .Replace("{id}", SampleId.ToString(), StringComparison.Ordinal);

            EndpointResultExtensions.ToStatusCode(error.Type).ShouldBe(status, error.Code);
            error.Description.ShouldBe(expectedMessage, error.Code);
        }
    }

    [Fact]
    public void ErrorsInCode_IncludesEveryErrorMember()
    {
        // A new error field or method that is missing from the list above would escape both tests.
        // Each member is named after the last part of its code: UsernameTaken returns Users.UsernameTaken.
        // Arrange
        Type[] errorClasses = [typeof(UserErrors), typeof(WorkItemErrors)];

        // Act
        var memberNames = errorClasses
            .SelectMany(type => type.GetMembers(BindingFlags.Public | BindingFlags.Static))
            .Where(member => (member is FieldInfo field && field.FieldType == typeof(Error))
                || (member is MethodInfo method && method.ReturnType == typeof(Error)))
            .Select(member => member.Name)
            .OrderBy(name => name);

        // Assert
        memberNames.ShouldBe(ErrorsInCode.Select(error => error.Code.Split('.')[1]).OrderBy(name => name));
    }

    private static Dictionary<string, (int Status, string Message)> ReadCatalogue()
    {
        var specification = File.ReadAllText(Path.Combine(FindRepositoryRoot(), "docs", "specification.md"));
        var section = specification[specification.IndexOf("### Error catalogue", StringComparison.Ordinal)..];
        section = section[..section.IndexOf("### Where each rule is checked", StringComparison.Ordinal)];

        return CatalogueRow().Matches(section).ToDictionary(
            match => match.Groups["code"].Value,
            match => (int.Parse(match.Groups["status"].Value, System.Globalization.CultureInfo.InvariantCulture),
                match.Groups["message"].Value.Trim()));
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "WorkItemTracker.sln")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("The repository root was not found.");
    }

    // A table row such as: | `Users.UsernameEmpty` | 400 | Username must not be empty. |
    [GeneratedRegex(@"^\| `(?<code>[A-Za-z]+\.[A-Za-z]+)` \| (?<status>\d{3}) \| (?<message>.+) \|\s*$", RegexOptions.Multiline)]
    private static partial Regex CatalogueRow();
}
