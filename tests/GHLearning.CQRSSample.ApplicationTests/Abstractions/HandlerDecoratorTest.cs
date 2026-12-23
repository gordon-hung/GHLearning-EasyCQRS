using System.Diagnostics;
using GHLearning.CQRSSample.Application.Abstractions.Behaviors;
using GHLearning.CQRSSample.Application.Abstractions.Messaging;
using GHLearning.CQRSSample.Application.Abstractions.Tracing;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using OpenTelemetry.Trace;

namespace GHLearning.CQRSSample.ApplicationTests.Abstractions;

public class HandlerDecoratorTest
{
	public sealed record Command : ICommand;

	public sealed record ResponseCommand : ICommand<string>;

	public sealed record Query : IQuery<string>;

	private readonly ICommandHandler<Command> _commandHandler = Substitute.For<ICommandHandler<Command>>();
	private readonly ICommandHandler<ResponseCommand, string> _responseHandler = Substitute.For<ICommandHandler<ResponseCommand, string>>();
	private readonly IQueryHandler<Query, string> _queryHandler = Substitute.For<IQueryHandler<Query, string>>();

	private LoggingDecorator.CommandBaseHandler<Command> LoggingCommand => new(_commandHandler, NullLogger<LoggingDecorator.CommandBaseHandler<Command>>.Instance);

	private LoggingDecorator.CommandHandler<ResponseCommand, string> LoggingResponse => new(_responseHandler, NullLogger<LoggingDecorator.CommandHandler<ResponseCommand, string>>.Instance);

	private LoggingDecorator.QueryHandler<Query, string> LoggingQuery => new(_queryHandler, NullLogger<LoggingDecorator.QueryHandler<Query, string>>.Instance);

	private TracingBaseCommandHandler<Command> TracingCommand => new(_commandHandler, TracerProvider.Default);

	private TracingCommandHandler<ResponseCommand, string> TracingResponse => new(_responseHandler, TracerProvider.Default);

	private TracingQueryHandler<Query, string> TracingQuery => new(_queryHandler, TracerProvider.Default);

	private void SetupResults()
	{
		_responseHandler.Handle(Arg.Any<ResponseCommand>(), Arg.Any<CancellationToken>()).Returns("command result");
		_queryHandler.Handle(Arg.Any<Query>(), Arg.Any<CancellationToken>()).Returns("query result");
	}

	private void SetupFailures()
	{
		// Thrown before a task exists.
		_commandHandler.Handle(Arg.Any<Command>(), Arg.Any<CancellationToken>()).Throws(new InvalidOperationException("command"));
		_responseHandler.Handle(Arg.Any<ResponseCommand>(), Arg.Any<CancellationToken>()).Throws(new InvalidOperationException("response"));
		_queryHandler.Handle(Arg.Any<Query>(), Arg.Any<CancellationToken>()).Throws(new InvalidOperationException("query"));
	}

	private void SetupAsyncFailures()
	{
		// Reported through the task, the way an async handler fails after its first await.
		_commandHandler.Handle(Arg.Any<Command>(), Arg.Any<CancellationToken>()).Returns(async _ => await FailAsync("command").ConfigureAwait(false));
		_responseHandler.Handle(Arg.Any<ResponseCommand>(), Arg.Any<CancellationToken>()).Returns(_ => FailAsync("response"));
		_queryHandler.Handle(Arg.Any<Query>(), Arg.Any<CancellationToken>()).Returns(_ => FailAsync("query"));
	}

	private static async Task<string> FailAsync(string message)
	{
		await Task.Yield();
		throw new InvalidOperationException(message);
	}

	[Fact]
	public async Task Logging_ForwardsToTheInnerHandler()
	{
		SetupResults();
		var command = new Command();

		await LoggingCommand.Handle(command, CancellationToken.None);

		await _commandHandler.Received(1).Handle(command, CancellationToken.None);
		Assert.Equal("command result", await LoggingResponse.Handle(new ResponseCommand(), CancellationToken.None));
		Assert.Equal("query result", await LoggingQuery.Handle(new Query(), CancellationToken.None));
	}

	[Fact]
	public async Task Logging_RethrowsInnerErrors()
	{
		SetupFailures();

		Assert.Equal("command", (await Assert.ThrowsAsync<InvalidOperationException>(() => LoggingCommand.Handle(new Command(), CancellationToken.None))).Message);
		Assert.Equal("response", (await Assert.ThrowsAsync<InvalidOperationException>(() => LoggingResponse.Handle(new ResponseCommand(), CancellationToken.None))).Message);
		Assert.Equal("query", (await Assert.ThrowsAsync<InvalidOperationException>(() => LoggingQuery.Handle(new Query(), CancellationToken.None))).Message);
	}

	[Fact]
	public async Task Tracing_ForwardsToTheInnerHandlerInsideASpan()
	{
		SetupResults();
		var command = new Command();
		var activities = await CaptureAsync(async () =>
		{
			await TracingCommand.Handle(command, CancellationToken.None).ConfigureAwait(true);
			Assert.Equal("command result", await TracingResponse.Handle(new ResponseCommand(), CancellationToken.None).ConfigureAwait(true));
			Assert.Equal("query result", await TracingQuery.Handle(new Query(), CancellationToken.None).ConfigureAwait(true));
		});

		await _commandHandler.Received(1).Handle(command, CancellationToken.None);
		Assert.Equal([nameof(Command), nameof(ResponseCommand), nameof(Query)], activities.Select(x => x.DisplayName));
		Assert.Equal(nameof(Command), activities[0].GetTagItem("TCommand"));
		Assert.Equal(nameof(String), activities[1].GetTagItem("TResponse"));
		Assert.Equal(nameof(Query), activities[2].GetTagItem("TQuery"));
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task Tracing_RecordsTheErrorAndRethrows(bool asynchronous)
	{
		if (asynchronous)
		{
			SetupAsyncFailures();
		}
		else
		{
			SetupFailures();
		}

		var activities = await CaptureAsync(async () =>
		{
			await Assert.ThrowsAsync<InvalidOperationException>(() => TracingCommand.Handle(new Command(), CancellationToken.None)).ConfigureAwait(true);
			await Assert.ThrowsAsync<InvalidOperationException>(() => TracingResponse.Handle(new ResponseCommand(), CancellationToken.None)).ConfigureAwait(true);
			await Assert.ThrowsAsync<InvalidOperationException>(() => TracingQuery.Handle(new Query(), CancellationToken.None)).ConfigureAwait(true);
		});

		Assert.Equal(3, activities.Count);
		Assert.All(activities, activity =>
		{
			Assert.Contains(activity.Events, x => x.Name == "exception");
			Assert.Equal(ActivityStatusCode.Error, activity.Status);
		});
	}

	[Fact]
	public async Task Tracing_KeepsTheSpanOpenUntilTheInnerHandlerCompletes()
	{
		var pending = new TaskCompletionSource();
		_commandHandler.Handle(Arg.Any<Command>(), Arg.Any<CancellationToken>()).Returns(pending.Task);
		var activities = new List<Activity>();

		await CaptureAsync(async () =>
		{
			var handling = TracingCommand.Handle(new Command(), CancellationToken.None);
			Assert.Empty(activities);
			pending.SetResult();
			await handling.ConfigureAwait(true);
		}, activities);

		Assert.Single(activities);
	}

	/// <summary>
	/// Collects the spans started by this test only, so tests running in parallel do not mix.
	/// </summary>
	private static async Task<List<Activity>> CaptureAsync(Func<Task> action, List<Activity>? activities = null)
	{
		activities ??= [];
		using var root = new Activity(nameof(HandlerDecoratorTest)).SetIdFormat(ActivityIdFormat.W3C).Start();
		using var listener = new ActivityListener
		{
			ShouldListenTo = source => source.Name == "GHLearning.CQRSSample.Application",
			Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
			ActivityStopped = activity =>
			{
				if (activity.TraceId == root.TraceId)
				{
					activities.Add(activity);
				}
			}
		};
		ActivitySource.AddActivityListener(listener);
		await action().ConfigureAwait(true);
		return activities;
	}
}
