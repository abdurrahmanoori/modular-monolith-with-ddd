// =============================================================================
// PHASE 6 — UNIT OF WORK (Infrastructure / BuildingBlocks Layer)
// =============================================================================
// UnitOfWork is called by UnitOfWorkCommandHandlerDecorator after every command.
// It is the bridge between the domain (events) and the database (persistence).
//
// COMMIT SEQUENCE (order matters):
//   1. DomainEventsDispatcher.DispatchEventsAsync()
//      → Collects all domain events from EF Core tracked entities
//      → Publishes each event via MediatR (in-process, synchronous)
//        → Notification handlers run (e.g. MeetingGroupProposedNotificationHandler)
//      → Serializes domain event notifications into the Outbox table
//        (for reliable cross-module delivery via background worker)
//
//   2. DbContext.SaveChangesAsync()
//      → Persists ALL changes in one database transaction:
//        - The new MeetingGroupProposal row
//        - Any Outbox messages added during event dispatch
//        - Any InternalCommand rows added during event dispatch
//
// WHY dispatch events BEFORE SaveChanges?
//   Notification handlers may add more EF Core tracked objects (e.g. Outbox messages,
//   InternalCommands). Those need to be included in the same SaveChanges call
//   so everything is committed atomically.
// =============================================================================

using CompanyName.MyMeetings.BuildingBlocks.Infrastructure.DomainEventsDispatching;
using Microsoft.EntityFrameworkCore;

namespace CompanyName.MyMeetings.BuildingBlocks.Infrastructure
{
    public class UnitOfWork : IUnitOfWork
    {
        // The EF Core DbContext for the current module (e.g. MeetingsContext).
        private readonly DbContext _context;

        // Responsible for collecting and publishing domain events from tracked entities.
        private readonly IDomainEventsDispatcher _domainEventsDispatcher;

        public UnitOfWork(
            DbContext context,
            IDomainEventsDispatcher domainEventsDispatcher)
        {
            this._context = context;
            this._domainEventsDispatcher = domainEventsDispatcher;
        }

        public async Task<int> CommitAsync(
            CancellationToken cancellationToken = default,
            Guid? internalCommandId = null)
        {
            // Step 1: Dispatch all domain events raised during the command execution.
            // This runs notification handlers synchronously and writes Outbox messages.
            await this._domainEventsDispatcher.DispatchEventsAsync();

            // Step 2: Save everything to the database in one atomic transaction.
            // This includes the aggregate changes AND any Outbox/InternalCommand rows
            // that were added during event dispatch above.
            return await _context.SaveChangesAsync(cancellationToken);
        }
    }
}
