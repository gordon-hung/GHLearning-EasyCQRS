using GHLearning.CQRSSample.Infrastructure;
using GHLearning.CQRSSample.Infrastructure.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace GHLearning.CQRSSample.InfrastructureTests;

public class DatabaseInitializerTest
{
	private sealed class ErrorCounter : ILogger<DatabaseInitializer>
	{
		public int Errors { get; private set; }

		public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

		public bool IsEnabled(LogLevel logLevel) => true;

		public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
			=> Errors += logLevel == LogLevel.Error ? 1 : 0;
	}

	private static async Task<int> CountErrorsAsync(Action<DbContextOptionsBuilder> configure)
	{
		var logger = new ErrorCounter();
		using var provider = new ServiceCollection()
			.AddDbContext<EasyDbContext>(configure)
			.BuildServiceProvider();
		using var sut = new DatabaseInitializer(provider.GetRequiredService<IServiceScopeFactory>(), logger);

		await sut.StartAsync(CancellationToken.None).ConfigureAwait(true);
		await sut.ExecuteTask!.ConfigureAwait(true);
		return logger.Errors;
	}

	[Fact]
	public async Task Start_CreatesTheDatabase()
		=> Assert.Equal(0, await CountErrorsAsync(options => options.UseInMemoryDatabase(nameof(Start_CreatesTheDatabase))));

	[Fact]
	public async Task Start_LogsFailuresAndKeepsTheApplicationRunning()
		=> Assert.Equal(1, await CountErrorsAsync(_ => throw new InvalidOperationException("unavailable")));
}
