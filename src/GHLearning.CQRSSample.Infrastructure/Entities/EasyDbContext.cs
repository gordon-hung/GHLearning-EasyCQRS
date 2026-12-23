using GHLearning.CQRSSample.Infrastructure.Entities.Models;
using Microsoft.EntityFrameworkCore;
using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.EntityFrameworkCore.Extensions;

namespace GHLearning.CQRSSample.Infrastructure.Entities;

public class EasyDbContext(DbContextOptions options) : DbContext(options)
{
	internal const string UniqueUsernameIndexName = "ux_users_username_not_deleted";

	public DbSet<UserEntity> Users { get; init; }

	protected override void OnModelCreating(ModelBuilder modelBuilder)
	{
		base.OnModelCreating(modelBuilder);
		modelBuilder.Entity<UserEntity>(entity =>
		{
			entity.ToCollection("users");

			// Deleting only marks the user, so deleted users are left out to let the username be registered again.
			entity.HasIndex(user => user.Username, UniqueUsernameIndexName)
				.IsUnique()
				.HasCreateIndexOptions(new CreateIndexOptions<BsonDocument>
				{
					PartialFilterExpression = new BsonDocument("deleted_at", BsonNull.Value)
				});
		});
	}
}
