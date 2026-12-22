using System.Diagnostics;
using GHLearning.EasyCQRS.Application.Abstractions.Behaviors;
using GHLearning.EasyCQRS.Application.Abstractions.Messaging;
using GHLearning.EasyCQRS.Application.Abstractions.Tracing;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using OpenTelemetry.Trace;

namespace GHLearning.EasyCQRS.ApplicationTests.Abstractions;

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
		// Thrown before a task exists, which is the case the tracing handlers record on the span.
		_commandHandler.Handle(Arg.Any<Command>(), Arg.Any<CancellationToken>()).Throws(new InvalidOperationException("command"));
		_responseHandler.Handle(Arg.Any<ResponseCommand>(), Arg.Any<CancellationToken>()).Throws(new InvalidOperationException("response"));
		_queryHandler.Handle(Arg.Any<Query>(), Arg.Any<CancellationToken>()).Throws(new InvalidOperationException("query"));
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

	[Fact]
	public async Task Tracing_RecordsTheErrorAndRethrows()
	{
		SetupFailures();
		var activities = await CaptureAsync(async () =>
		{
			await Assert.ThrowsAsync<InvalidOperationException>(() => TracingCommand.Handle(new Command(), CancellationToken.None)).ConfigureAwait(true);
			await Assert.ThrowsAsync<InvalidOperationException>(() => TracingResponse.Handle(new ResponseCommand(), CancellationToken.None)).ConfigureAwait(true);
			await Assert.ThrowsAsync<InvalidOperationException>(() => TracingQuery.Handle(new Query(), CancellationToken.None)).ConfigureAwait(true);
		});

		Assert.Equal(3, activities.Count);
		Assert.All(activities, activity => Assert.Contains(activity.Events, x => x.Name == "exception"));
	}

	/// <summary>
	/// Collects the spans started by this test only, so tests running in parallel do not mix.
	/// </summary>
	private static async Task<List<Activity>> CaptureAsync(Func<Task> action)
	{
		var activities = new List<Activity>();
		using var root = new Activity(nameof(HandlerDecoratorTest)).SetIdFormat(ActivityIdFormat.W3C).Start();
		using var listener = new ActivityListener
		{
			ShouldListenTo = source => source.Name == "GHLearning.EasyCQRS.Application",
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
