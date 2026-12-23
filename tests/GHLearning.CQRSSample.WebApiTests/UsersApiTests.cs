using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using CorrelationId;
using GHLearning.CQRSSample.Core.Users;
using GHLearning.CQRSSample.SharedKernel;
using GHLearning.CQRSSample.WebApi.Models.Users;

namespace GHLearning.CQRSSample.WebApiTests;

/// <summary>
/// Calls the API over HTTP with an in-memory database behind the real handlers and repository.
/// </summary>
public sealed class UsersApiTests : IDisposable
{
	private static readonly JsonSerializerOptions _SerializerOptions = new(JsonSerializerDefaults.Web)
	{
		Converters = { new JsonStringEnumConverter() }
	};

	private readonly IsolatedAppFactory _factory = new();
	private readonly HttpClient _client;

	public UsersApiTests() => _client = _factory.CreateClient();

	public void Dispose()
	{
		_client.Dispose();
		_factory.Dispose();
	}

	private async Task<CreateUserViewModel> CreateAsync(string username)
	{
		using var response = await _client.PostAsJsonAsync("/api/users", new CreateUserRequest(username, "password")).ConfigureAwait(true);
		Assert.Equal(HttpStatusCode.OK, response.StatusCode);
		return (await response.Content.ReadFromJsonAsync<CreateUserViewModel>().ConfigureAwait(true))!;
	}

	private Task<GetUserByUsernameViewModel?> GetAsync(string username)
		=> _client.GetFromJsonAsync<GetUserByUsernameViewModel>($"/api/users/{username}", _SerializerOptions);

	[Fact]
	public async Task CreatedUser_CanBeRead()
	{
		var created = await CreateAsync("someone");

		var user = await GetAsync("someone");

		Assert.NotNull(user);
		Assert.Equal(created.Code, user.Code);
		Assert.Equal("someone", user.Username);
		Assert.NotNull(user.RegisteredAt);
	}

	[Theory]
	[InlineData("someone")]
	[InlineData(" SomeOne ")]
	public async Task DuplicateUsername_IsRejected(string username)
	{
		var created = await CreateAsync("someone");

		using var response = await _client.PostAsJsonAsync("/api/users", new CreateUserRequest(username, "other password"));

		Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
		Assert.Contains("Username 'someone' already exists.", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
		Assert.Equal(created.Code, (await GetAsync("someone"))!.Code);
	}

	[Fact]
	public async Task DeletedUser_ChangesStatus()
	{
		await CreateAsync("someone");
		var before = (await GetAsync("someone"))!.Status;

		using var response = await _client.DeleteAsync("/api/users/someone");

		Assert.Equal(HttpStatusCode.OK, response.StatusCode);
		var after = await GetAsync("someone");
		Assert.True(after is null || after.Status != before);
	}

	[Fact]
	public async Task DeletedUsername_CanBeRegisteredAgain()
	{
		var first = await CreateAsync("someone");
		using var deleted = await _client.DeleteAsync("/api/users/someone");
		Assert.Equal(HttpStatusCode.OK, deleted.StatusCode);

		var second = await CreateAsync("someone");

		Assert.NotEqual(first.Code, second.Code);
		var user = await GetAsync("someone");
		Assert.Equal(second.Code, user!.Code);
		Assert.Equal(UserStatus.Active, user.Status);
	}

	[Fact]
	public async Task Password_CanBeChanged()
	{
		await CreateAsync("someone");

		using var response = await _client.PatchAsJsonAsync("/api/users/someone/password", new UpdateUserByPasswordRequest("new password"));

		Assert.Equal(HttpStatusCode.OK, response.StatusCode);
	}

	[Fact]
	public async Task Live_IsHealthyAndEchoesTheCorrelationId()
	{
		using var request = new HttpRequestMessage(HttpMethod.Get, "/live");
		request.Headers.Add(CorrelationIdOptions.DefaultHeader, "correlation");

		using var response = await _client.SendAsync(request);

		Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
		Assert.Equal("correlation", Assert.Single(response.Headers.GetValues(CorrelationIdOptions.DefaultHeader)));
		Assert.True(response.Headers.Contains(TraceHeaders.TraceFlag));
		Assert.Equal("Healthy", await _client.GetStringAsync("/healthz"));
	}

	[Fact]
	public async Task OpenApi_DescribesTheEndpoints()
		=> Assert.Contains("/api/users/{username}", await _client.GetStringAsync("/openapi/v1.json"), StringComparison.OrdinalIgnoreCase);
}
