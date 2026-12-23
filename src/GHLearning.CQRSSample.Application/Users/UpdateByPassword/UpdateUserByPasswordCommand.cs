using GHLearning.CQRSSample.Application.Abstractions.Messaging;

namespace GHLearning.CQRSSample.Application.Users.UpdateByPassword;
public record UpdateUserByPasswordCommand(
	string Username,
	string Password) : ICommand;
