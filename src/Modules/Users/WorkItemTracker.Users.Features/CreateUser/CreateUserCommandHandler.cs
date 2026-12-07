using WorkItemTracker.SharedKernel.Messaging;
using WorkItemTracker.SharedKernel.Results;
using WorkItemTracker.Users.Domain;

namespace WorkItemTracker.Users.Features.CreateUser;

internal sealed class CreateUserCommandHandler(IUserRepository userRepository)
    : ICommandHandler<CreateUserCommand, UserResponse>
{
    public async Task<Result<UserResponse>> HandleAsync(CreateUserCommand command, CancellationToken cancellationToken)
    {
        var usernameResult = Username.Create(command.Username);
        if (usernameResult.IsFailure)
        {
            return usernameResult.Error;
        }

        var username = usernameResult.Value;

        // Uniqueness spans all users, so the aggregate cannot check it alone.
        if (await userRepository.IsUsernameTakenAsync(username, cancellationToken))
        {
            return UserErrors.UsernameTaken(username);
        }

        var user = User.Create(username);
        await userRepository.AddAsync(user, cancellationToken);

        return new UserResponse(user.Id.Value, user.Username.Value);
    }
}
