using GHLearning.CQRSSample.Application.Abstractions.Messaging;

using OpenTelemetry.Trace;

namespace GHLearning.CQRSSample.Application.Abstractions.Tracing;

internal sealed class TracingBaseCommandHandler<TCommand> : ICommandHandler<TCommand>
	where TCommand : ICommand
{
	private readonly ICommandHandler<TCommand> _inner;
	private readonly Tracer _tracer;

	public TracingBaseCommandHandler(
		ICommandHandler<TCommand> inner,
		TracerProvider tracerProvider)
	{
		_inner = inner;
		_tracer = tracerProvider.GetTracer(
			typeof(TracingBaseCommandHandler<TCommand>).Assembly.GetName().Name!,
			typeof(TracingBaseCommandHandler<TCommand>).Assembly.GetName().Version?.ToString() ?? "1.0.0.0");
	}

	public async Task Handle(TCommand command, CancellationToken cancellationToken)
	{
		using var span = _tracer.StartActiveSpan(typeof(TCommand).Name);
		try
		{
			span.SetAttribute("TCommand", typeof(TCommand).Name);
			await _inner.Handle(command, cancellationToken).ConfigureAwait(false);
		}
		catch (Exception ex)
		{
			span.RecordException(ex);
			span.SetStatus(Status.Error);
			throw;
		}
	}
}
