namespace WorkItemTracker.SharedKernel.Results;

/// <summary>
/// The category of a failure. It tells the outer layer how to report the failure
/// (for example as an HTTP status code) without the domain knowing about HTTP.
/// </summary>
public enum ErrorType
{
    Validation,
    NotFound,
    Conflict
}
