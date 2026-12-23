using GHLearning.CQRSSample.Application.Abstractions.Messaging;
using GHLearning.CQRSSample.Application.Users.Create;
using GHLearning.CQRSSample.Application.Users.GetByUsername;
using GHLearning.CQRSSample.Application.Users.UpdateByPassword;
using GHLearning.CQRSSample.Application.Users.UpdateByStatusDelete;
using GHLearning.CQRSSample.Core.Users;
using GHLearning.CQRSSample.WebApi.Models.Users;
using Microsoft.AspNetCore.Mvc;

namespace GHLearning.CQRSSample.WebApi.Controllers;

[Route("api/[controller]")]
[ApiController]
public class UsersController : ControllerBase
{
	[HttpPost]
	[ProducesResponseType<CreateUserViewModel>(StatusCodes.Status200OK)]
	[ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
	public async Task<ActionResult<CreateUserViewModel>> CreateUserAsync(
		[FromServices] ICommandHandler<CreateUserCommand, CreateUserResponse> command,
		[FromBody] CreateUserRequest request)
	{
		if (request is null)
		{
			throw new ArgumentNullException(nameof(request), "Request cannot be null.");
		}

		try
		{
			var user = await command.Handle(
				command: new CreateUserCommand(
					Username: request.Username,
					Password: request.Password),
				cancellationToken: HttpContext.RequestAborted)
				.ConfigureAwait(false);

			return new CreateUserViewModel(user.Code);
		}
		catch (DuplicateUsernameException ex)
		{
			return Problem(detail: ex.Message, statusCode: StatusCodes.Status409Conflict);
		}
	}

	[HttpGet("{username}")]
	public async Task<GetUserByUsernameViewModel?> GetUserByUsernameAsync(
	[FromServices] IQueryHandler<GetUserByUsernameQuery, GetUserByUsernameResponse?> query,
	string username)
	{
		var user = await query.Handle(
			query: new GetUserByUsernameQuery(username),
			cancellationToken: HttpContext.RequestAborted)
			.ConfigureAwait(false);

		return user is null ? null : new GetUserByUsernameViewModel(
			Code: user.Code,
			Username: user.Username,
			Status: user.Status,
			CreatedAt: user.CreatedAt,
			UpdatedAt: user.UpdatedAt,
			RegisteredAt: user.RegisteredAt);
	}

	[HttpDelete("{username}")]
	public Task UpdateUserByStatusDeleteAsync(
		[FromServices] ICommandHandler<UpdateUserByStatusDeleteCommand> command,
		string username)
		=> command.Handle(
			command: new UpdateUserByStatusDeleteCommand(
				Username: username),
			cancellationToken: HttpContext.RequestAborted);

	[HttpPatch("{username}/Password")]
	public Task UpdateUserByPasswordAsync(
		[FromServices] ICommandHandler<UpdateUserByPasswordCommand> command,
		string username,
		[FromBody] UpdateUserByPasswordRequest request)
		=> command.Handle(
			command: new UpdateUserByPasswordCommand(
				Username: username,
				Password: request.Password),
			cancellationToken: HttpContext.RequestAborted);
}
