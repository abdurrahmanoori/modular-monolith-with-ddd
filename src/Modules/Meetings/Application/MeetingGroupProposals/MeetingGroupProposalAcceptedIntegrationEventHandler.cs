// =============================================================================
// PHASE 7 — INTEGRATION EVENT HANDLER (Application Layer)
// =============================================================================
// This handler is triggered when the Administration module publishes
// MeetingGroupProposalAcceptedIntegrationEvent to the In-Memory Event Bus.
//
// This happens AFTER an administrator has reviewed and accepted the proposal
// via the Administration module's own endpoint.
//
// WHAT THIS HANDLER DOES:
//   It does NOT process the acceptance directly.
//   Instead, it schedules an AcceptMeetingGroupProposalCommand as an
//   InternalCommand — writing it to the meetings.InternalCommands DB table.
//
// WHY schedule instead of handle directly?
//   Reliability. If the system crashes right now, the command is already
//   persisted in the DB. The Quartz.NET background worker will pick it up
//   and retry it automatically. This is the "Outbox/Inbox" pattern for commands.
//
// FLOW POSITION:
//   Administration module → Event Bus → HERE
//     → CommandsScheduler.EnqueueAsync(AcceptMeetingGroupProposalCommand)
//       → INSERT INTO meetings.InternalCommands
//         → Quartz background worker picks it up → Phase 8
// =============================================================================

using CompanyName.MyMeetings.Modules.Administration.IntegrationEvents.MeetingGroupProposals;
using CompanyName.MyMeetings.Modules.Meetings.Application.Configuration.Commands;
using CompanyName.MyMeetings.Modules.Meetings.Application.MeetingGroupProposals.AcceptMeetingGroupProposal;
using MediatR;

namespace CompanyName.MyMeetings.Modules.Meetings.Application.MeetingGroupProposals
{
    public class MeetingGroupProposalAcceptedIntegrationEventHandler :
        INotificationHandler<MeetingGroupProposalAcceptedIntegrationEvent>
    {
        // CommandsScheduler writes the command to the InternalCommands DB table.
        // It does NOT execute the command immediately.
        private readonly ICommandsScheduler _commandsScheduler;

        public MeetingGroupProposalAcceptedIntegrationEventHandler(ICommandsScheduler commandsScheduler)
        {
            _commandsScheduler = commandsScheduler;
        }

        public async Task Handle(MeetingGroupProposalAcceptedIntegrationEvent notification, CancellationToken cancellationToken)
        {
            // Schedule AcceptMeetingGroupProposalCommand for async execution.
            // This inserts a row into meetings.InternalCommands with:
            //   - Id: new Guid
            //   - Type: full class name of AcceptMeetingGroupProposalCommand
            //   - Data: JSON-serialized command
            //   - ProcessedDate: NULL (not yet processed)
            await _commandsScheduler.EnqueueAsync(new AcceptMeetingGroupProposalCommand(
                Guid.NewGuid(),
                notification.MeetingGroupProposalId));
        }
    }
}
