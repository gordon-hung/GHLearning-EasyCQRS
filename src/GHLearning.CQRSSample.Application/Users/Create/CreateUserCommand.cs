using GHLearning.CQRSSample.Application.Abstractions.Messaging;

namespace GHLearning.CQRSSample.Application.Users.Create;
public record CreateUserCommand(
	string Username,
	string Password) : ICommand<CreateUserResponse>;
