// =============================================================================
// PHASE 9 — ACCEPT PROPOSAL COMMAND HANDLER (Application Layer)
// =============================================================================
// This handler is executed by ProcessInternalCommandsCommandHandler after
// AcceptMeetingGroupProposalCommand is picked up from the InternalCommands table.
//
// WHAT IT DOES:
//   1. Loads the MeetingGroupProposal aggregate from the database
//   2. Calls proposal.Accept() — a domain method that:
//      - Checks the business rule (cannot accept twice)
//      - Changes status to Accepted
//      - Raises MeetingGroupProposalAcceptedDomainEvent
//
// WHAT HAPPENS NEXT:
//   When UnitOfWorkCommandHandlerDecorator commits:
//     → DomainEventsDispatcher publishes MeetingGroupProposalAcceptedDomainEvent
//       → MeetingGroupProposalAcceptedNotificationHandler schedules
//         CreateNewMeetingGroupCommand (Phase 10)
//     → DbContext.SaveChangesAsync() persists the status change
//
// FLOW POSITION:
//   Quartz job → ProcessInternalCommandsCommandHandler
//     → CommandsExecutor → Decorators → HERE
//       → proposal.Accept() raises domain event
//         → UnitOfWork commits → event dispatched
//           → CreateNewMeetingGroupCommand scheduled
// =============================================================================

using CompanyName.MyMeetings.Modules.Meetings.Application.Configuration.Commands;
using CompanyName.MyMeetings.Modules.Meetings.Domain.MeetingGroupProposals;

namespace CompanyName.MyMeetings.Modules.Meetings.Application.MeetingGroupProposals.AcceptMeetingGroupProposal
{
    internal class AcceptMeetingGroupProposalCommandHandler : ICommandHandler<AcceptMeetingGroupProposalCommand>
    {
        private readonly IMeetingGroupProposalRepository _meetingGroupProposalRepository;

        public AcceptMeetingGroupProposalCommandHandler(IMeetingGroupProposalRepository meetingGroupProposalRepository)
        {
            _meetingGroupProposalRepository = meetingGroupProposalRepository;
        }

        public async Task Handle(AcceptMeetingGroupProposalCommand request, CancellationToken cancellationToken)
        {
            // Load the proposal aggregate from the database.
            // EF Core tracks it — any changes will be saved when UnitOfWork commits.
            var meetingGroupProposal = await _meetingGroupProposalRepository.GetByIdAsync(new MeetingGroupProposalId(request.MeetingGroupProposalId));

            // Call the domain method to accept the proposal.
            // This enforces the business rule (cannot accept twice) and raises
            // MeetingGroupProposalAcceptedDomainEvent.
            meetingGroupProposal.Accept();

            // No explicit SaveChanges call — UnitOfWorkCommandHandlerDecorator
            // will commit after this method returns.
        }
    }
}
