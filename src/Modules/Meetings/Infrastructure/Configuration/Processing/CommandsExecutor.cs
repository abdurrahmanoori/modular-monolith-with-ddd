// =============================================================================
// PHASE 2 — COMMANDS EXECUTOR (Infrastructure Layer)
// =============================================================================
// CommandsExecutor is the internal engine that actually dispatches a command
// through MediatR inside the module's own Autofac IoC container.
//
// WHY a separate IoC scope?
//   Each command gets its own lifetime scope so that EF Core DbContext,
//   repositories, and decorators are all scoped to that single command execution.
//   This prevents state leaking between commands.
//
// WHAT happens when mediator.Send(command) is called?
//   MediatR resolves the handler for the command type. But because of how
//   Autofac is configured, the handler is wrapped in decorators:
//
//   ValidationCommandHandlerDecorator
//     → LoggingCommandHandlerDecorator
//       → UnitOfWorkCommandHandlerDecorator
//         → actual CommandHandler (e.g. ProposeMeetingGroupCommandHandler)
//
// This class is also called by ProcessInternalCommandsCommandHandler when
// background jobs replay commands from the InternalCommands DB table.
// =============================================================================

using Autofac;
using CompanyName.MyMeetings.Modules.Meetings.Application.Contracts;
using MediatR;

namespace CompanyName.MyMeetings.Modules.Meetings.Infrastructure.Configuration.Processing
{
    internal static class CommandsExecutor
    {
        // Executes a void command (no return value).
        // Opens a fresh Autofac lifetime scope, resolves MediatR, and sends the command.
        // The scope is disposed after the command completes, releasing all scoped services.
        internal static async Task Execute(ICommand command)
        {
            using (var scope = MeetingsCompositionRoot.BeginLifetimeScope())
            {
                var mediator = scope.Resolve<IMediator>();
                await mediator.Send(command);
            }
        }

        // Executes a command that returns a result (e.g. a newly created entity's Guid).
        internal static async Task<TResult> Execute<TResult>(ICommand<TResult> command)
        {
            using (var scope = MeetingsCompositionRoot.BeginLifetimeScope())
            {
                var mediator = scope.Resolve<IMediator>();
                return await mediator.Send(command);
            }
        }
    }
}
