using CorrelationId.Abstractions;
using GHLearning.EasyCQRS.Core.Users;
using GHLearning.EasyCQRS.Infrastructure;
using GHLearning.EasyCQRS.Infrastructure.DependencyInjection;
using GHLearning.EasyCQRS.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GHLearning.EasyCQRS.InfrastructureTests;

public class ServiceCollectionExtensionsTest
{
	[Fact]
	public void AddInfrastructure_RegistersTheImplementations()
	{
		using var provider = new ServiceCollection()
			.AddLogging()
			.AddInfrastructure((_, options) => options.UseInMemoryDatabase(nameof(ServiceCollectionExtensionsTest)))
			.BuildServiceProvider();
		using var scope = provider.CreateScope();

		Assert.IsType<UserRepository>(scope.ServiceProvider.GetRequiredService<IUserRepository>());
		Assert.IsType<UserCodeGenerator>(provider.GetRequiredService<IUserCodeGenerator>());
		Assert.IsType<PasswordHasher>(provider.GetRequiredService<IPasswordHasher>());
		Assert.IsType<SequentialGuidGenerator>(provider.GetRequiredService<ISequentialGuidGenerator>());
		Assert.IsType<CustomCorrelationIdProvider>(provider.GetRequiredService<ICorrelationIdProvider>());
	}
}
