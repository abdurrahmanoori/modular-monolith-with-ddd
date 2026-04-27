// =============================================================================
// PHASE 2 — MODULE ENTRY POINT (Infrastructure Layer)
// =============================================================================
// MeetingsModule is the SINGLE public facade of the entire Meetings module.
// It implements IMeetingsModule which is the only interface the outside world
// (API, other modules) can use to interact with this module.
//
// This enforces the modular monolith boundary:
//   - No other module or the API can directly instantiate handlers, repositories,
//     or domain objects from this module.
//   - All communication goes through this class.
//
// FLOW:
//   Controller calls _meetingsModule.ExecuteCommandAsync(command)
//     → MeetingsModule.ExecuteCommandAsync(command)
//       → CommandsExecutor.Execute(command)
//         → Opens Autofac IoC scope → resolves MediatR → sends command
//           → Decorator pipeline runs → real handler executes
// =============================================================================

using Autofac;
using CompanyName.MyMeetings.Modules.Meetings.Application.Contracts;
using CompanyName.MyMeetings.Modules.Meetings.Infrastructure.Configuration;
using CompanyName.MyMeetings.Modules.Meetings.Infrastructure.Configuration.Processing;
using MediatR;

namespace CompanyName.MyMeetings.Modules.Meetings.Infrastructure
{
    public class MeetingsModule : IMeetingsModule
    {
        // Executes a command that returns a result (e.g. returns a new Guid after creating something).
        // Delegates to CommandsExecutor which opens the module's own IoC scope.
        public async Task<TResult> ExecuteCommandAsync<TResult>(ICommand<TResult> command)
        {
            return await CommandsExecutor.Execute(command);
        }

        // Executes a command that returns no result (fire-and-forget style commands).
        // This is the path taken by ProposeMeetingGroupCommand.
        public async Task ExecuteCommandAsync(ICommand command)
        {
            await CommandsExecutor.Execute(command);
        }

        // Executes a query (read-only, no UnitOfWork, no domain events).
        // Opens a fresh Autofac scope, resolves MediatR, and sends the query directly.
        public async Task<TResult> ExecuteQueryAsync<TResult>(IQuery<TResult> query)
        {
            using (var scope = MeetingsCompositionRoot.BeginLifetimeScope())
            {
                var mediator = scope.Resolve<IMediator>();

                return await mediator.Send(query);
            }
        }
    }
}
