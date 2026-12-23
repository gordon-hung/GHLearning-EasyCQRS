using GHLearning.CQRSSample.Application.Abstractions.Messaging;
using GHLearning.CQRSSample.Core.Users;
using GHLearning.CQRSSample.Core.Users.Models;
using GHLearning.CQRSSample.SharedKernel;

namespace GHLearning.CQRSSample.Application.Users.UpdateByPassword;
internal class UpdateUserByPasswordCommandHandler(
	TimeProvider timeProvider,
	IPasswordHasher passwordHasher,
	IUserRepository userRepository) : ICommandHandler<UpdateUserByPasswordCommand>
{
	public async Task Handle(UpdateUserByPasswordCommand command, CancellationToken cancellationToken)
	{
		var user = await userRepository.GetByUsernameAsync(command.Username, cancellationToken).ConfigureAwait(false)
			?? throw new ArgumentException($"User with username '{command.Username}' does not exist.", nameof(command.Username));

		var passwordHash = passwordHasher.HashPassword(command.Password);

		var operationAt = timeProvider.GetUtcNow();

		await userRepository.UpdateByPasswordAsync(
			parameter: new UpdatedByPasswordParameter(
				Code: user.Code,
				Password: passwordHash,
				OperationAt: operationAt),
			cancellationToken: cancellationToken)
			.ConfigureAwait(false);
	}
}