using GHLearning.EasyCQRS.Application.Abstractions.Behaviors;
using GHLearning.EasyCQRS.Application.Abstractions.Messaging;
using GHLearning.EasyCQRS.Application.DependencyInjection;
using GHLearning.EasyCQRS.Application.Users.Create;
using GHLearning.EasyCQRS.Application.Users.GetByUsername;
using GHLearning.EasyCQRS.Application.Users.UpdateByPassword;
using GHLearning.EasyCQRS.Core.Users;
using GHLearning.EasyCQRS.SharedKernel;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using OpenTelemetry.Trace;

namespace GHLearning.EasyCQRS.ApplicationTests.DependencyInjection;

public class ServiceCollectionExtensionsTest
{
	[Fact]
	public void AddApplication_WrapsEveryHandlerWithLogging()
	{
		using var provider = new ServiceCollection()
			.AddLogging()
			.AddSingleton(TracerProvider.Default)
			.AddSingleton(TimeProvider.System)
			.AddSingleton(Substitute.For<IUserRepository>())
			.AddSingleton(Substitute.For<IUserCodeGenerator>())
			.AddSingleton(Substitute.For<IPasswordHasher>())
			.AddApplication()
			.BuildServiceProvider();

		Assert.IsType<LoggingDecorator.CommandHandler<CreateUserCommand, CreateUserResponse>>(
			provider.GetRequiredService<ICommandHandler<CreateUserCommand, CreateUserResponse>>());
		Assert.IsType<LoggingDecorator.CommandBaseHandler<UpdateUserByPasswordCommand>>(
			provider.GetRequiredService<ICommandHandler<UpdateUserByPasswordCommand>>());
		Assert.Contains(
			provider.GetServices<IQueryHandler<GetUserByUsernameQuery, GetUserByUsernameResponse?>>(),
			x => x is LoggingDecorator.QueryHandler<GetUserByUsernameQuery, GetUserByUsernameResponse?>);
	}

	[Fact]
	public void AddCQRSInstrumentation_ListensToTheApplicationSource()
	{
		var builder = Substitute.For<TracerProviderBuilder>();

		Assert.Same(builder, builder.AddCQRSInstrumentation());

		builder.Received(1).AddSource("GHLearning.EasyCQRS.Application");
	}
}
