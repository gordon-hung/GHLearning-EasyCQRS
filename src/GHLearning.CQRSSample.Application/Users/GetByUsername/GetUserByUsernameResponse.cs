using GHLearning.CQRSSample.Core.Users;

namespace GHLearning.CQRSSample.Application.Users.GetByUsername;
public record GetUserByUsernameResponse(
	string Code,
	string Username,
	UserStatus Status,
	DateTimeOffset CreatedAt,
	DateTimeOffset UpdatedAt,
	DateTimeOffset? RegisteredAt);
