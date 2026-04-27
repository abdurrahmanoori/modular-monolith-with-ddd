// =============================================================================
// PHASE 3 — DECORATOR PIPELINE: STEP 2 — LOGGING (Infrastructure Layer)
// =============================================================================
// This is the SECOND decorator in the pipeline, running after validation passes.
//
// WHAT IT DOES:
//   1. Enriches the Serilog log context with:
//      - CorrelationId from the HTTP request (for tracing across logs)
//      - Command Id (unique per command instance)
//   2. Logs "Executing command {CommandName}" before calling the next decorator
//   3. Logs "Command processed successful" after the next decorator returns
//   4. Logs the exception and re-throws if anything fails downstream
//
// NOTE: Recurring commands (background jobs like ProcessInternalCommandsCommand)
//   skip logging enrichment and are passed through directly to avoid noise.
//
// PIPELINE ORDER:
//   ValidationDecorator
//     → LoggingDecorator ← YOU ARE HERE
//       → UnitOfWorkDecorator
//         → ProposeMeetingGroupCommandHandler
// =============================================================================

using CompanyName.MyMeetings.BuildingBlocks.Application;
using CompanyName.MyMeetings.Modules.Meetings.Application.Configuration.Commands;
using CompanyName.MyMeetings.Modules.Meetings.Application.Contracts;
using Serilog;
using Serilog.Context;
using Serilog.Core;
using Serilog.Events;

namespace CompanyName.MyMeetings.Modules.Meetings.Infrastructure.Configuration.Processing
{
    internal class LoggingCommandHandlerDecorator<T> : ICommandHandler<T>
        where T : ICommand
    {
        private readonly ILogger _logger;

        // Used to read the CorrelationId from the current HTTP request context,
        // so all log entries for a single request share the same CorrelationId.
        private readonly IExecutionContextAccessor _executionContextAccessor;

        // The next handler in the decorator chain.
        private readonly ICommandHandler<T> _decorated;

        public LoggingCommandHandlerDecorator(
            ILogger logger,
            IExecutionContextAccessor executionContextAccessor,
            ICommandHandler<T> decorated)
        {
            _logger = logger;
            _executionContextAccessor = executionContextAccessor;
            _decorated = decorated;
        }

        public async Task Handle(T command, CancellationToken cancellationToken)
        {
            // Recurring commands (Quartz background jobs) are passed through without
            // logging enrichment — they run on a schedule and don't have an HTTP context.
            if (command is IRecurringCommand)
            {
                await _decorated.Handle(command, cancellationToken);
                return;
            }

            // Push CorrelationId and CommandId into the Serilog log context.
            // Every log entry written inside this using block will include these properties.
            using (
                LogContext.Push(
                    new RequestLogEnricher(_executionContextAccessor),
                    new CommandLogEnricher(command)))
            {
                try
                {
                    // Log that the command is starting — useful for timing and tracing.
                    this._logger.Information(
                        "Executing command {Command}",
                        command.GetType().Name);

                    // Pass to the next decorator (UnitOfWorkDecorator → real handler).
                    await _decorated.Handle(command, cancellationToken);

                    this._logger.Information("Command {Command} processed successful", command.GetType().Name);
                }
                catch (Exception exception)
                {
                    // Log the full exception with stack trace, then re-throw so the
                    // error still propagates up to the controller.
                    this._logger.Error(exception, "Command {Command} processing failed", command.GetType().Name);
                    throw;
                }
            }
        }

        // Enriches each log entry with the Command's unique Id.
        // Allows filtering all logs for a specific command execution.
        private class CommandLogEnricher : ILogEventEnricher
        {
            private readonly ICommand _command;

            public CommandLogEnricher(ICommand command)
            {
                _command = command;
            }

            public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
            {
                logEvent.AddOrUpdateProperty(new LogEventProperty(
                    "Context",
                    new ScalarValue($"Command:{_command.Id.ToString()}")));
            }
        }

        // Enriches each log entry with the HTTP request's CorrelationId.
        // Allows tracing a single user request across multiple log entries.
        private class RequestLogEnricher : ILogEventEnricher
        {
            private readonly IExecutionContextAccessor _executionContextAccessor;

            public RequestLogEnricher(IExecutionContextAccessor executionContextAccessor)
            {
                _executionContextAccessor = executionContextAccessor;
            }

            public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
            {
                if (_executionContextAccessor.IsAvailable)
                {
                    logEvent.AddOrUpdateProperty(new LogEventProperty(
                        "CorrelationId",
                        new ScalarValue(_executionContextAccessor.CorrelationId)));
                }
            }
        }
    }
}
