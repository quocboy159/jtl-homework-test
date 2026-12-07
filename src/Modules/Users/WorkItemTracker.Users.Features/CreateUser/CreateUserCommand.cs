using WorkItemTracker.SharedKernel.Messaging;

namespace WorkItemTracker.Users.Features.CreateUser;

/// <summary>Creates a user. Carries raw input; the domain decides whether it is valid.</summary>
public sealed record CreateUserCommand(string Username) : ICommand<UserResponse>;
