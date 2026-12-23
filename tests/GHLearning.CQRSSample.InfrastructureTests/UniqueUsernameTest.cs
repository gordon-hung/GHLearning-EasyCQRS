using System.Net;
using System.Reflection;
using GHLearning.CQRSSample.Core.Users;
using GHLearning.CQRSSample.Core.Users.Models;
using GHLearning.CQRSSample.Infrastructure;
using GHLearning.CQRSSample.Infrastructure.Entities;
using GHLearning.CQRSSample.Infrastructure.Entities.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.Core.Clusters;
using MongoDB.Driver.Core.Connections;
using MongoDB.Driver.Core.Servers;
using MongoDB.EntityFrameworkCore.Extensions;

namespace GHLearning.CQRSSample.InfrastructureTests;

/// <summary>
/// The in-memory database does not enforce indexes, so the index definition and the error MongoDB reports are checked separately.
/// </summary>
public class UniqueUsernameTest
{
	private sealed class FailingSaveInterceptor(Exception exception) : SaveChangesInterceptor
	{
		public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
			=> ValueTask.FromException<InterceptionResult<int>>(exception);
	}

	private static readonly CreatedParameter _Parameter = new("code", "Username", "password", DateTimeOffset.UnixEpoch);

	private static EasyDbContext CreateContext(params IInterceptor[] interceptors)
		=> new(new DbContextOptionsBuilder<EasyDbContext>()
			.UseInMemoryDatabase(Guid.NewGuid().ToString())
			.AddInterceptors(interceptors)
			.Options);

	private static UserEntity CreateUser(string code, DateTime? deletedAt)
		=> new()
		{
			Code = code,
			Username = "username",
			Password = "password",
			Status = deletedAt is null ? UserStatus.Active : UserStatus.Deleted,
			CreatedAt = DateTime.UnixEpoch,
			UpdatedAt = DateTime.UnixEpoch,
			DeletedAt = deletedAt
		};

	/// <summary>
	/// Builds the error of a rejected insert; the driver keeps the constructor of the write error internal.
	/// </summary>
	private static MongoBulkWriteException<BsonDocument> CreateDuplicateKeyException(string indexName)
	{
		var error = (BulkWriteError)Activator.CreateInstance(
			typeof(BulkWriteError),
			BindingFlags.Instance | BindingFlags.NonPublic,
			null,
			[0, ServerErrorCategory.DuplicateKey, 11000, $"E11000 duplicate key error collection: easy.users index: {indexName} dup key: {{ }}", new BsonDocument()],
			null)!;
		return new MongoBulkWriteException<BsonDocument>(
			new ConnectionId(new ServerId(new ClusterId(), new DnsEndPoint("mongodb.invalid", 27017))),
			new BulkWriteResult<BsonDocument>.Unacknowledged(1, []),
			[error],
			null,
			[]);
	}

	[Fact]
	public void Index_IsUniqueAndLeavesOutDeletedUsers()
	{
		using var context = CreateContext();
		var index = Assert.Single(context.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(UserEntity))!.GetIndexes());

		Assert.Equal(nameof(UserEntity.Username), Assert.Single(index.Properties).Name);
		Assert.True(index.IsUnique);
		var options = Assert.IsType<CreateIndexOptions<BsonDocument>>(((IConventionIndex)index).GetCreateIndexOptions());
		var filter = options.PartialFilterExpression.Render(new RenderArgs<BsonDocument>(
			MongoDB.Bson.Serialization.Serializers.BsonDocumentSerializer.Instance,
			MongoDB.Bson.Serialization.BsonSerializer.SerializerRegistry));
		Assert.Equal(new BsonDocument("deleted_at", BsonNull.Value), filter);
	}

	[Fact]
	public async Task CreateAsync_UsernameTakenMeanwhile_ThrowsDuplicateUsername()
	{
		var error = CreateDuplicateKeyException(EasyDbContext.UniqueUsernameIndexName);
		using var context = CreateContext(new FailingSaveInterceptor(new DbUpdateException("failed", error)));

		var exception = await Assert.ThrowsAsync<DuplicateUsernameException>(() => new UserRepository(context).CreateAsync(_Parameter));

		Assert.Equal("username", exception.Username);
	}

	[Fact]
	public async Task CreateAsync_OtherDuplicateKey_IsNotReportedAsUsername()
	{
		var error = CreateDuplicateKeyException("_id_");
		using var context = CreateContext(new FailingSaveInterceptor(error));

		Assert.Same(error, await Assert.ThrowsAsync<MongoBulkWriteException<BsonDocument>>(() => new UserRepository(context).CreateAsync(_Parameter)));
	}

	[Fact]
	public async Task DeletedUsers_DoNotTakeTheUsername()
	{
		using var context = CreateContext();
		var sut = new UserRepository(context);
		context.Users.AddRange(
			CreateUser("older", DateTime.UnixEpoch),
			CreateUser("newer", DateTime.UnixEpoch.AddDays(1)));
		await context.SaveChangesAsync();

		Assert.False(await sut.ExistsByUsernameAsync("username"));
		Assert.Equal("newer", (await sut.GetByUsernameAsync("username"))!.Code);

		context.Users.Add(CreateUser("current", null));
		await context.SaveChangesAsync();

		Assert.True(await sut.ExistsByUsernameAsync("username"));
		Assert.Equal("current", (await sut.GetByUsernameAsync("username"))!.Code);
	}
}
