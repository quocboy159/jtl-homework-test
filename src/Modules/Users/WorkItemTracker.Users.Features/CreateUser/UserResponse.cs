namespace WorkItemTracker.Users.Features.CreateUser;

/// <summary>A user as the web contract shows it. Returned by both <c>POST /users</c> and <c>GET /users/{id}</c>.</summary>
public sealed record UserResponse(Guid Id, string Username);
