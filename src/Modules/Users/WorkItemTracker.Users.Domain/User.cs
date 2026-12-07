using WorkItemTracker.SharedKernel.Domain;

namespace WorkItemTracker.Users.Domain;

/// <summary>
/// A person who can be assigned work. The aggregate root of the Users module.
/// It can only be created with a valid <see cref="Domain.Username"/>, so an invalid user cannot exist.
/// </summary>
public sealed class User : AggregateRoot<UserId>
{
    private User(UserId id, Username username)
        : base(id) => Username = username;

    // Used by Entity Framework Core when it reads a user from the database.
    private User()
        : base(default) => Username = null!;

    public Username Username { get; private set; }

    public static User Create(Username username)
    {
        ArgumentNullException.ThrowIfNull(username);

        return new User(UserId.New(), username);
    }
}
