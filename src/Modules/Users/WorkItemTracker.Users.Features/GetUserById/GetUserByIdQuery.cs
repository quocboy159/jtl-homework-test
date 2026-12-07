using WorkItemTracker.SharedKernel.Messaging;
using WorkItemTracker.Users.Domain;
using WorkItemTracker.Users.Features.CreateUser;

namespace WorkItemTracker.Users.Features.GetUserById;

public sealed record GetUserByIdQuery(UserId UserId) : IQuery<UserResponse>;
