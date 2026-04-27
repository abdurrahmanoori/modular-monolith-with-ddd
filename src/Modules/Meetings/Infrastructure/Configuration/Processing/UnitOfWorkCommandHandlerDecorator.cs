// =============================================================================
// PHASE 3 — DECORATOR PIPELINE: STEP 3 — UNIT OF WORK (Infrastructure Layer)
// =============================================================================
// This is the THIRD and final decorator — the last wrapper before the real handler.
// It is responsible for committing all changes made during the command execution.
//
// WHAT IT DOES:
//   1. Calls the real handler (e.g. ProposeMeetingGroupCommandHandler)
//   2. If the command is an InternalCommandBase (a background job command),
//      marks it as processed in the InternalCommands DB table
//   3. Calls _unitOfWork.CommitAsync() which:
//        a. Dispatches all domain events collected during the handler execution
//        b. Saves all EF Core tracked changes to the database in one transaction
//
// WHY commit here and not in the handler?
//   The handler should only contain business logic. Committing is infrastructure
//   concern. By doing it here, every command automatically gets a transaction
//   without the handler needing to know about it.
//
// PIPELINE ORDER:
//   ValidationDecorator
//     → LoggingDecorator
//       → UnitOfWorkDecorator ← YOU ARE HERE
//         → ProposeMeetingGroupCommandHandler (real handler)
// =============================================================================

using CompanyName.MyMeetings.BuildingBlocks.Infrastructure;
using CompanyName.MyMeetings.Modules.Meetings.Application.Configuration.Commands;
using CompanyName.MyMeetings.Modules.Meetings.Application.Contracts;
using Microsoft.EntityFrameworkCore;

namespace CompanyName.MyMeetings.Modules.Meetings.Infrastructure.Configuration.Processing
{
    internal class UnitOfWorkCommandHandlerDecorator<T> : ICommandHandler<T>
        where T : ICommand
    {
        // The next handler in the chain — the real command handler.
        private readonly ICommandHandler<T> _decorated;

        // UnitOfWork wraps DomainEventsDispatcher + EF Core SaveChanges.
        private readonly IUnitOfWork _unitOfWork;

        // Direct access to MeetingsContext is needed to mark InternalCommands as processed.
        private readonly MeetingsContext _meetingContext;

        public UnitOfWorkCommandHandlerDecorator(
            ICommandHandler<T> decorated,
            IUnitOfWork unitOfWork,
            MeetingsContext meetingContext)
        {
            _decorated = decorated;
            _unitOfWork = unitOfWork;
            _meetingContext = meetingContext;
        }

        public async Task Handle(T command, CancellationToken cancellationToken)
        {
            // Step 1: Execute the real handler.
            // At this point domain objects are modified and domain events are queued,
            // but nothing is saved to the database yet.
            await this._decorated.Handle(command, cancellationToken);

            // Step 2: If this command came from the InternalCommands table (a background job),
            // stamp it with a ProcessedDate so the background worker won't pick it up again.
            if (command is InternalCommandBase)
            {
                var internalCommand =
                    await _meetingContext.InternalCommands.FirstOrDefaultAsync(
                        x => x.Id == command.Id,
                        cancellationToken: cancellationToken);

                if (internalCommand != null)
                {
                    internalCommand.ProcessedDate = DateTime.UtcNow;
                }
            }

            // Step 3: Commit.
            // This calls UnitOfWork.CommitAsync() which:
            //   a. DomainEventsDispatcher.DispatchEventsAsync()
            //      → publishes domain events via MediatR (in-process)
            //      → serializes domain event notifications into the Outbox table
            //   b. DbContext.SaveChangesAsync()
            //      → persists all EF Core tracked changes to the database
            await this._unitOfWork.CommitAsync(cancellationToken);
        }
    }
}
