// =============================================================================
// PHASE 9 — DOMAIN EVENT NOTIFICATION HANDLER (Application Layer)
// =============================================================================
// This handler is triggered by DomainEventsDispatcher when it publishes
// MeetingGroupProposalAcceptedNotification via MediatR (inside UnitOfWork.CommitAsync,
// after AcceptMeetingGroupProposalCommandHandler runs).
//
// PURPOSE:
//   React to the proposal being accepted by scheduling the next step:
//   creating the actual MeetingGroup entity.
//
// WHY schedule instead of creating the MeetingGroup directly here?
//   1. This handler runs INSIDE the UnitOfWork commit of the Accept command.
//      Creating the MeetingGroup here would mix two separate business operations
//      into one transaction — violating the single responsibility principle.
//   2. Scheduling via InternalCommands gives us retry capability if the
//      MeetingGroup creation fails.
//
// WHAT HAPPENS NEXT:
//   CommandsScheduler writes CreateNewMeetingGroupCommand to the DB.
//   The Quartz background worker picks it up and executes Phase 10.
//
// FLOW POSITION:
//   AcceptMeetingGroupProposalCommandHandler.Handle()
//     → proposal.Accept() raises MeetingGroupProposalAcceptedDomainEvent
//     → UnitOfWork.CommitAsync()
//       → DomainEventsDispatcher publishes notification
//         → HERE: schedules CreateNewMeetingGroupCommand
//       → DbContext.SaveChangesAsync()
// =============================================================================

using CompanyName.MyMeetings.Modules.Meetings.Application.Configuration.Commands;
using CompanyName.MyMeetings.Modules.Meetings.Application.MeetingGroups.CreateNewMeetingGroup;
using MediatR;

namespace CompanyName.MyMeetings.Modules.Meetings.Application.MeetingGroupProposals.AcceptMeetingGroupProposal
{
    internal class MeetingGroupProposalAcceptedNotificationHandler : INotificationHandler<MeetingGroupProposalAcceptedNotification>
    {
        private readonly ICommandsScheduler _commandsScheduler;

        internal MeetingGroupProposalAcceptedNotificationHandler(ICommandsScheduler commandsScheduler)
        {
            _commandsScheduler = commandsScheduler;
        }

        public async Task Handle(MeetingGroupProposalAcceptedNotification notification, CancellationToken cancellationToken)
        {
            // Schedule CreateNewMeetingGroupCommand for async execution.
            // The MeetingGroupProposalId links the new group back to the accepted proposal —
            // the proposal's data (name, description, location, creator) will be used
            // to populate the MeetingGroup aggregate.
            await _commandsScheduler.EnqueueAsync(
                new CreateNewMeetingGroupCommand(
                    Guid.NewGuid(),
                    notification.DomainEvent.MeetingGroupProposalId));
        }
    }
}
