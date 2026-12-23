using GHLearning.CQRSSample.Application.Abstractions.Messaging;

namespace GHLearning.CQRSSample.Application.Users.GetByUsername;
public record GetUserByUsernameQuery(string Username) : IQuery<GetUserByUsernameResponse?>;
