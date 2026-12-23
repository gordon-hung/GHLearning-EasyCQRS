using System.Transactions;
using GHLearning.CQRSSample.Application.Users.Create;
using GHLearning.CQRSSample.Core.Users;
using GHLearning.CQRSSample.Core.Users.Models;
using GHLearning.CQRSSample.SharedKernel;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace GHLearning.CQRSSample.ApplicationTests.Users.Create;

public class CreateUserCommandHandlerTest
{
	[Fact]
	public async Task Handle()
	{
		// Arrange
		var fakeLogger = NullLogger<CreateUserCommandHandler>.Instance;
		var fakeTimeProvider = NSubstitute.Substitute.For<TimeProvider>();
		var fakeUserCodeGenerator = NSubstitute.Substitute.For<IUserCodeGenerator>();
		var fakePasswordHasher = NSubstitute.Substitute.For<IPasswordHasher>();
		var fakeUserRepository = NSubstitute.Substitute.For<IUserRepository>();

		var command = new CreateUserCommand(
			Username: "username",
			Password: "password");

		_ = fakeUserRepository
			.ExistsByUsernameAsync(
			username: Arg.Is(command.Username),
			cancellationToken: Arg.Any<CancellationToken>())
			.Returns(false);

		var code = "code";
		_ = fakeUserCodeGenerator
			.NewCodeAsync(
			cancellationToken: Arg.Any<CancellationToken>())
			.Returns(code);

		_ = fakeUserRepository
			.ExistsAsync(
			code: Arg.Is(code),
			cancellationToken: Arg.Any<CancellationToken>())
			.Returns(false);

		var hashedPassword = "hashedPassword";
		_ = fakePasswordHasher
			.HashPassword(
			plainPassword: Arg.Is(command.Password))
			.Returns(hashedPassword);

		var operationAt = DateTimeOffset.UtcNow;
		_ = fakeTimeProvider
			.GetUtcNow()
			.Returns(operationAt);

		// Act
		var sut = new CreateUserCommandHandler(
			logger: fakeLogger,
			timeProvider: fakeTimeProvider,
			userCodeGenerator: fakeUserCodeGenerator,
			passwordHasher: fakePasswordHasher,
			userRepository: fakeUserRepository);
		var actual = await sut.Handle(command, CancellationToken.None).ConfigureAwait(false);

		// Assert
		Assert.NotNull(actual);
		Assert.Equal(code, actual.Code);

		_ = fakeUserRepository
			.Received(1)
			.CreateAsync(
				parameter: Arg.Is<CreatedParameter>(p =>
					p.Code == code &&
					p.Username == command.Username.ToLower().Trim() &&
					p.Password == hashedPassword &&
					p.OperationAt == operationAt.UtcDateTime),
				cancellationToken: Arg.Any<CancellationToken>());

		// One write only: a failure in between must not leave a half registered user that takes the username.
		Assert.Equal(
			[nameof(IUserRepository.ExistsByUsernameAsync), nameof(IUserRepository.ExistsAsync), nameof(IUserRepository.CreateAsync)],
			fakeUserRepository.ReceivedCalls().Select(x => x.GetMethodInfo().Name));
	}

	[Theory]
	[InlineData("username")]
	[InlineData(" UserName ")]
	public async Task Handle_UsernameAlreadyExists_ThrowsAndCreatesNothing(string username)
	{
		// Arrange
		var fakeUserRepository = Substitute.For<IUserRepository>();
		_ = fakeUserRepository
			.ExistsByUsernameAsync("username", Arg.Any<CancellationToken>())
			.Returns(true);

		var sut = new CreateUserCommandHandler(
			logger: NullLogger<CreateUserCommandHandler>.Instance,
			timeProvider: TimeProvider.System,
			userCodeGenerator: Substitute.For<IUserCodeGenerator>(),
			passwordHasher: Substitute.For<IPasswordHasher>(),
			userRepository: fakeUserRepository);

		// Act
		var exception = await Assert.ThrowsAsync<DuplicateUsernameException>(
			() => sut.Handle(new CreateUserCommand(username, "password"), CancellationToken.None));

		// Assert
		Assert.Equal("Username 'username' already exists.", exception.Message);
		await fakeUserRepository
			.DidNotReceiveWithAnyArgs()
			.CreateAsync(default!, default);
	}

	[Fact]
	public async Task Handle_WritesWithoutAnAmbientTransaction()
	{
		// The MongoDB provider throws when it saves inside a TransactionScope.
		var ambient = new List<Transaction?>();
		var fakeUserRepository = Substitute.For<IUserRepository>();
		_ = fakeUserRepository
			.CreateAsync(Arg.Any<CreatedParameter>(), Arg.Any<CancellationToken>())
			.Returns(_ =>
			{
				ambient.Add(Transaction.Current);
				return Task.CompletedTask;
			});

		var sut = new CreateUserCommandHandler(
			logger: NullLogger<CreateUserCommandHandler>.Instance,
			timeProvider: TimeProvider.System,
			userCodeGenerator: Substitute.For<IUserCodeGenerator>(),
			passwordHasher: Substitute.For<IPasswordHasher>(),
			userRepository: fakeUserRepository);

		await sut.Handle(new CreateUserCommand("username", "password"), CancellationToken.None);

		Assert.Null(Assert.Single(ambient));
	}

	[Fact]
	public async Task Handle_CodeAlreadyExists_ThrowsAndCreatesNothing()
	{
		// Arrange
		var fakeUserCodeGenerator = Substitute.For<IUserCodeGenerator>();
		_ = fakeUserCodeGenerator
			.NewCodeAsync(Arg.Any<CancellationToken>())
			.Returns("code");

		var fakeUserRepository = Substitute.For<IUserRepository>();
		_ = fakeUserRepository
			.ExistsAsync("code", Arg.Any<CancellationToken>())
			.Returns(true);

		var sut = new CreateUserCommandHandler(
			logger: NullLogger<CreateUserCommandHandler>.Instance,
			timeProvider: TimeProvider.System,
			userCodeGenerator: fakeUserCodeGenerator,
			passwordHasher: Substitute.For<IPasswordHasher>(),
			userRepository: fakeUserRepository);

		// Act
		var exception = await Assert.ThrowsAsync<InvalidOperationException>(
			() => sut.Handle(new CreateUserCommand("username", "password"), CancellationToken.None));

		// Assert
		Assert.Equal("User code 'code' already exists.", exception.Message);
		await fakeUserRepository
			.DidNotReceiveWithAnyArgs()
			.CreateAsync(default!, default);
	}
}
