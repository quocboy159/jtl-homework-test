namespace WorkItemTracker.SharedKernel.Results;

/// <summary>
/// An expected business failure, described by a stable machine-readable code
/// and a human-readable description.
/// </summary>
public sealed record Error(string Code, string Description, ErrorType Type)
{
    public static Error Validation(string code, string description) => new(code, description, ErrorType.Validation);

    public static Error NotFound(string code, string description) => new(code, description, ErrorType.NotFound);

    public static Error Conflict(string code, string description) => new(code, description, ErrorType.Conflict);
}
