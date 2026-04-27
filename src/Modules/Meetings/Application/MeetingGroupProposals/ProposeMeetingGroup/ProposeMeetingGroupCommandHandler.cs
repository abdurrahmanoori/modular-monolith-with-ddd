// =============================================================================
// PHASE 4 — COMMAND HANDLER (Application Layer)
// =============================================================================
// This is the real handler — the first place actual work happens after the
// decorator pipeline (Validation → Logging → UnitOfWork) has run.
//
// RESPONSIBILITIES:
//   1. Orchestrate the use case — it knows WHAT to do but not HOW the domain works.
//   2. Call the Domain to create the MeetingGroupProposal aggregate.
//   3. Persist the new aggregate via the repository interface.
//   4. Return the new proposal's Id back to the controller.
//
// IMPORTANT — The handler does NOT call SaveChanges directly.
// That is handled by UnitOfWorkCommandHandlerDecorator after this method returns.
//
// FLOW POSITION:
//   Controller → MeetingsModule → CommandsExecutor → Decorators → HERE
//   After this returns → UnitOfWorkDecorator commits → domain events fire
// =============================================================================

using CompanyName.MyMeetings.Modules.Meetings.Application.Configuration.Commands;
using CompanyName.MyMeetings.Modules.Meetings.Domain.MeetingGroupProposals;
using CompanyName.MyMeetings.Modules.Meetings.Domain.MeetingGroups;
using CompanyName.MyMeetings.Modules.Meetings.Domain.Members;

namespace CompanyName.MyMeetings.Modules.Meetings.Application.MeetingGroupProposals.ProposeMeetingGroup
{
    internal class ProposeMeetingGroupCommandHandler : ICommandHandler<ProposeMeetingGroupCommand, Guid>
    {
        // Repository interface — the handler only knows the abstraction, not EF Core.
        // The real implementation (MeetingGroupProposalRepository) lives in Infrastructure.
        private readonly IMeetingGroupProposalRepository _meetingGroupProposalRepository;

        // Provides the currently authenticated member's Id.
        // The proposal is always linked to the member who submitted it.
        private readonly IMemberContext _memberContext;

        internal ProposeMeetingGroupCommandHandler(
            IMeetingGroupProposalRepository meetingGroupProposalRepository,
            IMemberContext memberContext)
        {
            _meetingGroupProposalRepository = meetingGroupProposalRepository;
            _memberContext = memberContext;
        }

        public async Task<Guid> Handle(ProposeMeetingGroupCommand request, CancellationToken cancellationToken)
        {
            // Step 1: Call the Domain factory method to create the aggregate.
            // MeetingGroupProposal.ProposeNew() sets all private fields,
            // sets status to InVerification, and raises MeetingGroupProposedDomainEvent.
            // No database call happens here — the domain is pure in-memory logic.
            var meetingGroupProposal = MeetingGroupProposal.ProposeNew(
                request.Name,
                request.Description,
                MeetingGroupLocation.CreateNew(request.LocationCity, request.LocationCountryCode),
                _memberContext.MemberId);

            // Step 2: Hand the new aggregate to the repository.
            // This tells EF Core to start tracking the entity — it is NOT saved yet.
            // SaveChanges is called later by UnitOfWorkCommandHandlerDecorator.
            await _meetingGroupProposalRepository.AddAsync(meetingGroupProposal);

            // Step 3: Return the new proposal's Id to the controller.
            return meetingGroupProposal.Id.Value;
        }
    }
}
