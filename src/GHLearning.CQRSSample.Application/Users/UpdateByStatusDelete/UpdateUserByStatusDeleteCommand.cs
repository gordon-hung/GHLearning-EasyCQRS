using GHLearning.CQRSSample.Application.Abstractions.Messaging;

namespace GHLearning.CQRSSample.Application.Users.UpdateByStatusDelete;
public record UpdateUserByStatusDeleteCommand(
	string Username) : ICommand;
