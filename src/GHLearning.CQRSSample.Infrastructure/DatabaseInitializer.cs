using GHLearning.CQRSSample.Infrastructure.Entities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace GHLearning.CQRSSample.Infrastructure;

/// <summary>
/// Creates the missing collections and indexes when the application starts, without delaying the startup.
/// </summary>
internal sealed class DatabaseInitializer(
	IServiceScopeFactory serviceScopeFactory,
	ILogger<DatabaseInitializer> logger) : BackgroundService
{
	protected override async Task ExecuteAsync(CancellationToken stoppingToken)
	{
		try
		{
			using var scope = serviceScopeFactory.CreateScope();
			await scope.ServiceProvider
				.GetRequiredService<EasyDbContext>()
				.Database
				.EnsureCreatedAsync(stoppingToken)
				.ConfigureAwait(false);
		}
		catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
		{
			// Existing duplicate usernames also end up here: the index cannot be created until they are cleaned up.
			logger.LogError(ex, "Failed to create the database indexes. Duplicate usernames are not blocked by the database.");
		}
	}
}
