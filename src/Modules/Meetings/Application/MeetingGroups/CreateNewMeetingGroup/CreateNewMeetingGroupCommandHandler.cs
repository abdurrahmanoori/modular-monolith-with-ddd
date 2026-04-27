// =============================================================================
// PHASE 10 — CREATE MEETING GROUP COMMAND HANDLER (Application Layer)
// =============================================================================
// This is the FINAL application-layer step in the MeetingGroup creation flow.
// It is executed by the Quartz background worker after CreateNewMeetingGroupCommand
// is picked up from the InternalCommands table.
//
// WHAT IT DOES:
//   1. Loads the accepted MeetingGroupProposal from the database
//   2. Calls proposal.CreateMeetingGroup() — a domain method that delegates to
//      MeetingGroup.CreateBasedOnProposal() (the internal factory on the aggregate)
//   3. Adds the new MeetingGroup to the repository (EF Core starts tracking it)
//
// WHAT HAPPENS INSIDE proposal.CreateMeetingGroup():
//   → MeetingGroup.CreateBasedOnProposal() is called
//     → Private MeetingGroup constructor runs:
//       - Sets Id, _name, _description, _creatorId, _location, _createDate
//       - Raises MeetingGroupCreatedDomainEvent
//       - Creates the first MeetingGroupMember (the creator, as Organizer)
//
// WHAT HAPPENS AFTER this handler returns:
//   UnitOfWorkCommandHandlerDecorator commits:
//     → DomainEventsDispatcher publishes MeetingGroupCreatedDomainEvent
//     → DbContext.SaveChangesAsync() writes:
//       - meetings.MeetingGroups row
//       - meetings.MeetingGroupMembers row (the creator as Organizer)
//
// FLOW POSITION:
//   Quartz job → ProcessInternalCommandsCommandHandler
//     → CommandsExecutor → Decorators → HERE
//       → proposal.CreateMeetingGroup() → MeetingGroup domain object created
//         → UnitOfWork commits → saved to DB
// =============================================================================

using CompanyName.MyMeetings.Modules.Meetings.Application.Configuration.Commands;
using CompanyName.MyMeetings.Modules.Meetings.Domain.MeetingGroupProposals;
using CompanyName.MyMeetings.Modules.Meetings.Domain.MeetingGroups;

namespace CompanyName.MyMeetings.Modules.Meetings.Application.MeetingGroups.CreateNewMeetingGroup
{
    internal class CreateNewMeetingGroupCommandHandler : ICommandHandler<CreateNewMeetingGroupCommand>
    {
        // Repository for saving the new MeetingGroup to the database.
        private readonly IMeetingGroupRepository _meetingGroupRepository;

        // Repository for loading the accepted MeetingGroupProposal.
        private readonly IMeetingGroupProposalRepository _meetingGroupProposalRepository;

        internal CreateNewMeetingGroupCommandHandler(
            IMeetingGroupRepository meetingGroupRepository,
            IMeetingGroupProposalRepository meetingGroupProposalRepository)
        {
            _meetingGroupRepository = meetingGroupRepository;
            _meetingGroupProposalRepository = meetingGroupProposalRepository;
        }

        public async Task Handle(CreateNewMeetingGroupCommand request, CancellationToken cancellationToken)
        {
            // Step 1: Load the accepted proposal.
            // The proposal holds all the data needed to create the group:
            // name, description, location, and the creator's MemberId.
            var meetingGroupProposal = await _meetingGroupProposalRepository.GetByIdAsync(request.MeetingGroupProposalId);

            // Step 2: Call the domain method to create the MeetingGroup.
            // This calls MeetingGroup.CreateBasedOnProposal() internally,
            // which sets all private fields, raises MeetingGroupCreatedDomainEvent,
            // and creates the first MeetingGroupMember (creator as Organizer).
            var meetingGroup = meetingGroupProposal.CreateMeetingGroup();

            // Step 3: Register the new aggregate with EF Core.
            // SaveChanges is NOT called here — UnitOfWorkCommandHandlerDecorator does it.
            await _meetingGroupRepository.AddAsync(meetingGroup);
        }
    }
}
