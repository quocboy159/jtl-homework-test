namespace WorkItemTracker.Users.Domain;

/// <summary>
/// The identifier of a <see cref="User"/>. A distinct type, so a user identifier cannot be passed
/// where another identifier is expected. The server creates it; clients never choose it.
/// </summary>
public readonly record struct UserId(Guid Value)
{
    public static UserId New() => new(Guid.NewGuid());

    public override string ToString() => Value.ToString();
}
