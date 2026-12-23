using GHLearning.CQRSSample.Core.Users;

namespace GHLearning.CQRSSample.WebApi.Models.Users;

public record GetUserByUsernameViewModel(
	string Code,
	string Username,
	UserStatus Status,
	DateTimeOffset CreatedAt,
	DateTimeOffset UpdatedAt,
	DateTimeOffset? RegisteredAt);