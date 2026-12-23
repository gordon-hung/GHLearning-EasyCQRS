namespace GHLearning.CQRSSample.Core.Users;

public class DuplicateUsernameException(string username, Exception? innerException = null)
	: Exception($"Username '{username}' already exists.", innerException)
{
	public string Username { get; } = username;
}
